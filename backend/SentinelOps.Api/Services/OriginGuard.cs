using System.Security.Cryptography;
using System.Text;

namespace SentinelOps.Api.Services;

/// <summary>
/// Optionally locks the API to the frontend server. When ORIGIN_SECRET is set, requests
/// must carry X-Origin-Secret (attached by the frontend's proxy), so the raw API URL
/// gets a 403 instead of data.
///
/// Off unless ORIGIN_SECRET is set (local dev, tests). Exempt: liveness endpoints, and
/// the machine endpoints that carry their own X-Agent-Secret auth (/api/agents/* for
/// remote agents, /internal/tick for the cron). The dashboard's GET /api/agents fleet
/// list has no trailing slash, so it stays guarded.
/// </summary>
public static class OriginGuard
{
    public const string HeaderName = "X-Origin-Secret";

    public static bool IsExempt(PathString path) =>
        path == "/" || path == "/health"
        || path.StartsWithSegments("/api/agents/checks") || path.StartsWithSegments("/api/agents/heartbeat")
        || path.StartsWithSegments("/internal/tick");

    public static void UseOriginGuard(this WebApplication app)
    {
        // Via configuration (which includes env vars) so tests can set it per host.
        var expected = app.Configuration["ORIGIN_SECRET"];
        if (string.IsNullOrEmpty(expected))
        {
            app.Logger.LogWarning("ORIGIN_SECRET not set — API is reachable without going through the frontend.");
            return;
        }

        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        app.Use(async (context, next) =>
        {
            if (!IsExempt(context.Request.Path))
            {
                var providedBytes = Encoding.UTF8.GetBytes(context.Request.Headers[HeaderName].ToString());
                if (providedBytes.Length != expectedBytes.Length || !CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }
            }
            await next(context);
        });
    }
}
