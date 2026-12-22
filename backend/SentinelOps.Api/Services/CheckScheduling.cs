using System.Security.Cryptography;
using System.Text;

namespace SentinelOps.Api.Services;

/// <summary>One pass of "run whatever checks are due, heartbeat if due" for this process's region.</summary>
public interface ICheckTicker
{
    /// <returns>The number of checks performed in this pass.</returns>
    Task<int> TickAsync(CancellationToken ct);
}

/// <summary>
/// Decides who drives check passes. By default an in-process timer loop runs them. On
/// serverless platforms that throttle CPU between requests and scale idle instances to
/// zero (detected via K_SERVICE), the loop is off and an external scheduler calls
/// POST /internal/tick instead, so every check runs inside a live request.
/// </summary>
public static class CheckScheduling
{
    /// <summary>
    /// BACKGROUND_CHECKS=true/false overrides; otherwise the loop is off only where
    /// K_SERVICE is set (Knative/Cloud Run-style serverless platforms).
    /// </summary>
    public static bool BackgroundLoopEnabled =>
        bool.TryParse(Environment.GetEnvironmentVariable("BACKGROUND_CHECKS"), out var explicitValue)
            ? explicitValue
            : string.IsNullOrEmpty(Environment.GetEnvironmentVariable("K_SERVICE"));

    /// <summary>Constant-time compare against AGENT_SHARED_SECRET; false when it isn't configured.</summary>
    public static bool IsValidAgentSecret(string? provided)
    {
        var expected = Environment.GetEnvironmentVariable("AGENT_SHARED_SECRET");
        if (string.IsNullOrEmpty(expected)) return false;

        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var providedBytes = Encoding.UTF8.GetBytes(provided ?? "");
        return expectedBytes.Length == providedBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }

    /// <summary>
    /// POST /internal/tick — runs one check pass inside this request and returns once it's
    /// done, so the platform keeps the CPU allocated for the whole pass. Same X-Agent-Secret
    /// as the agent endpoints, so no extra secret needs configuring per service.
    /// </summary>
    public static void MapTickEndpoint(this WebApplication app)
    {
        app.MapPost("/internal/tick", async (HttpContext http, ICheckTicker ticker) =>
        {
            if (!IsValidAgentSecret(http.Request.Headers["X-Agent-Secret"].ToString()))
            {
                return Results.Unauthorized();
            }

            var started = DateTimeOffset.UtcNow;
            var checks = await ticker.TickAsync(http.RequestAborted);
            return Results.Ok(new
            {
                region = MonitorCheckService.RegionId,
                checks,
                durationMs = (int)(DateTimeOffset.UtcNow - started).TotalMilliseconds,
            });
        });
    }
}
