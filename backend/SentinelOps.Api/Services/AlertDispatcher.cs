using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using SentinelOps.Api.Data;

namespace SentinelOps.Api.Services;

/// <summary>An incident state change worth pushing to a phone: "detected" or "recovered".</summary>
public record IncidentChange(string IncidentId, string Type, string Message);

public record AlertMessage(string Title, string Body, bool Urgent, string? IncidentId);

/// <summary>
/// Pushes incident alerts to every enabled notification channel. It's a single-user
/// app, so there's no per-monitor routing — every incident goes everywhere.
///
/// Supported channel types: "ntfy" (target = topic URL like https://ntfy.sh/my-topic,
/// or a bare topic name), "slack" and "webhook" (target = webhook URL). Other types
/// (email, pagerduty) are stored but skipped until a sender exists for them.
///
/// Sends are awaited inline (not fire-and-forget) so they finish inside the
/// /internal/tick request on platforms that throttle CPU after the response.
/// A failing channel is logged and never fails the check that triggered it.
///
/// NTFY_TOKEN (optional): a ntfy.sh access token. ntfy.sh rate-limits anonymous
/// publishes per IP; authenticated sends count against the account instead. Only
/// sent to ntfy.sh.
///
/// DEMO_MODE=true disables all outbound alert delivery (see DemoMode).
/// </summary>
public class AlertDispatcher(IHttpClientFactory httpClientFactory, IConfiguration configuration, ILogger<AlertDispatcher> logger)
{
    public const string HttpClientName = "alerts";
    public static readonly string[] SupportedTypes = ["ntfy", "slack", "webhook"];

    public static AlertMessage ForIncident(string monitorName, IncidentChange change) => change.Type == "recovered"
        ? new AlertMessage($"✅ {monitorName} recovered", change.Message, Urgent: false, change.IncidentId)
        : new AlertMessage($"🚨 {monitorName} is down", change.Message, Urgent: true, change.IncidentId);

    public async Task NotifyAllAsync(AppDbContext db, AlertMessage alert, CancellationToken ct)
    {
        var channels = await db.NotificationChannels.Where(c => c.Enabled).ToListAsync(ct);
        await Task.WhenAll(channels.Select(async channel =>
        {
            try
            {
                await SendAsync(channel, alert, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Alert to channel {ChannelId} ({Type}) failed", channel.Id, channel.Type);
            }
        }));
    }

    /// <summary>Sends to one channel; throws on failure so the "Send test" endpoint can report it.</summary>
    public async Task SendAsync(NotificationChannelEntity channel, AlertMessage alert, CancellationToken ct)
    {
        if (DemoMode.IsEnabled(configuration))
        {
            logger.LogInformation("[demo] Alert to channel {ChannelId} ({Type}) suppressed: {Title}", channel.Id, channel.Type, alert.Title);
            return;
        }

        var client = httpClientFactory.CreateClient(HttpClientName);
        using var response = channel.Type switch
        {
            "ntfy" => await client.SendAsync(NtfyRequest(channel.Target, alert, configuration["NTFY_TOKEN"]), ct),
            "slack" => await client.PostAsJsonAsync(channel.Target, new { text = $"*{alert.Title}*\n{alert.Body}" }, ct),
            "webhook" => await client.PostAsJsonAsync(channel.Target, new
            {
                title = alert.Title,
                message = alert.Body,
                urgent = alert.Urgent,
                incidentId = alert.IncidentId,
                url = IncidentUrl(alert.IncidentId),
            }, ct),
            _ => null,
        };

        if (response is null)
        {
            logger.LogDebug("Skipping channel {ChannelId}: no sender for type {Type}", channel.Id, channel.Type);
            return;
        }
        response.EnsureSuccessStatusCode();
    }

    private static HttpRequestMessage NtfyRequest(string target, AlertMessage alert, string? token)
    {
        var url = target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || target.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? target
            : $"https://ntfy.sh/{target.Trim('/')}";

        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(alert.Body) };
        if (!string.IsNullOrEmpty(token) && request.RequestUri?.Host == "ntfy.sh")
        {
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        }
        // Headers must be ASCII; ntfy's "Tags" header renders emoji names as icons.
        request.Headers.TryAddWithoutValidation("Title", alert.Title.Replace("✅ ", "").Replace("🚨 ", ""));
        request.Headers.TryAddWithoutValidation("Priority", alert.Urgent ? "urgent" : "default");
        request.Headers.TryAddWithoutValidation("Tags", alert.Urgent ? "rotating_light" : "white_check_mark");
        if (IncidentUrl(alert.IncidentId) is { } click)
        {
            request.Headers.TryAddWithoutValidation("Click", click);
        }
        return request;
    }

    /// <summary>Deep link into the dashboard, using the first FRONTEND_ORIGINS entry.</summary>
    private static string? IncidentUrl(string? incidentId)
    {
        var origin = (Environment.GetEnvironmentVariable("FRONTEND_ORIGINS") ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault();
        return origin is null || incidentId is null ? null : $"{origin.TrimEnd('/')}/incidents/{incidentId}";
    }
}
