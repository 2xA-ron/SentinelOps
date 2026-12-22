using System.Net.Sockets;
using Npgsql;

namespace SentinelOps.Api.Services;

/// <summary>
/// DEMO_MODE=true makes a local demo safe to run on any machine:
///
///  * Outbound connections (monitor checks AND alert webhooks) can only reach hosts on an
///    allowlist — loopback by default, extendable with DEMO_ALLOWED_HOSTS (comma-separated,
///    e.g. the name of a container on the compose network). The check is made at connect
///    time, on the hostname actually being dialled, so redirects and DNS tricks can't
///    escape it (redirects are also disabled).
///  * Alert delivery (ntfy / Slack / webhook) is suppressed and only logged.
///  * Monitor URLs outside the allowlist are rejected with a 400 when created or edited.
///  * The API refuses to start if its database or Redis host is not local.
///
/// Off by default: with DEMO_MODE unset the API behaves as a normal deployment.
/// </summary>
public static class DemoMode
{
    private static readonly string[] LoopbackHosts = ["localhost", "127.0.0.1", "::1", "[::1]"];

    // Hosts the demo infrastructure (compose services) may live on.
    private static readonly string[] LocalInfraHosts = [.. LoopbackHosts, "postgres", "redis"];

    public static bool IsEnabled(IConfiguration configuration) => IsEnabled(configuration["DEMO_MODE"]);

    /// <summary>
    /// Unset or empty means off. "true"/"1"/"yes"/"on" mean on and "false"/"0"/"no"/"off" mean off
    /// (case-insensitive). Anything else is a typo, and failing open would silently turn a demo
    /// into a normal deployment, so it throws instead.
    /// </summary>
    public static bool IsEnabled(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        return normalized switch
        {
            null or "" or "false" or "0" or "no" or "off" => false,
            "true" or "1" or "yes" or "on" => true,
            _ => throw new InvalidOperationException("DEMO_MODE must be 'true' or 'false' (or unset). Refusing to start with an unrecognised value."),
        };
    }

    public static string[] AllowedHosts(IConfiguration configuration) =>
    [
        .. LoopbackHosts,
        .. (configuration["DEMO_ALLOWED_HOSTS"] ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
    ];

    public static bool IsHostAllowed(string? host, IEnumerable<string> allowedHosts) =>
        !string.IsNullOrEmpty(host) && allowedHosts.Contains(host, StringComparer.OrdinalIgnoreCase);

    public static bool IsAllowedTarget(string? url, IEnumerable<string> allowedHosts) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme is "http" or "https"
        && IsHostAllowed(uri.Host, allowedHosts);

    /// <summary>Throws at startup if the database or Redis host is not a local one.</summary>
    public static void AssertLocalInfrastructure(string postgresConnectionString, string? redisConnection)
    {
        var dbHost = new NpgsqlConnectionStringBuilder(postgresConnectionString).Host;
        if (!IsHostAllowed(dbHost, LocalInfraHosts))
        {
            throw new InvalidOperationException("DEMO_MODE refuses to start: CONNECTION_STRING must point at a local database (localhost or the compose 'postgres' service).");
        }

        if (!string.IsNullOrWhiteSpace(redisConnection))
        {
            // StackExchange.Redis format: "host[:port][,host[:port]...][,option=value...]".
            var endpoints = redisConnection.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(token => !token.Contains('='));
            foreach (var endpoint in endpoints)
            {
                var host = endpoint.StartsWith('[') ? endpoint[..(endpoint.IndexOf(']') + 1)] : endpoint.Split(':')[0];
                if (!IsHostAllowed(host, LocalInfraHosts))
                {
                    throw new InvalidOperationException("DEMO_MODE refuses to start: every REDIS_CONNECTION endpoint must be local (localhost or the compose 'redis' service).");
                }
            }
        }
    }

    /// <summary>An HTTP handler that refuses to open a connection to any host not on the allowlist.</summary>
    public static SocketsHttpHandler CreateGuardedHandler(IReadOnlyCollection<string> allowedHosts) => new()
    {
        AllowAutoRedirect = false,
        ConnectCallback = async (context, cancellationToken) =>
        {
            if (!IsHostAllowed(context.DnsEndPoint.Host, allowedHosts))
            {
                throw new HttpRequestException($"DEMO_MODE blocked an outbound connection to '{context.DnsEndPoint.Host}'.");
            }

            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(context.DnsEndPoint, cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        },
    };
}
