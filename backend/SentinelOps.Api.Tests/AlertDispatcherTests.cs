using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SentinelOps.Api.Data;
using SentinelOps.Api.Services;

namespace SentinelOps.Api.Tests;

public class AlertDispatcherTests
{
    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<(HttpRequestMessage Request, string Body)> Sent { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            Sent.Add((request, body));
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private static (AlertDispatcher, RecordingHandler) Create(string? ntfyToken = null)
    {
        var handler = new RecordingHandler();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["NTFY_TOKEN"] = ntfyToken })
            .Build();
        return (new AlertDispatcher(new StubFactory(handler), config, NullLogger<AlertDispatcher>.Instance), handler);
    }

    [Fact]
    public async Task Ntfy_BareTopic_PostsUrgentAlertToNtfySh()
    {
        var (dispatcher, handler) = Create();
        var channel = new NotificationChannelEntity { Id = "c1", Type = "ntfy", Target = "my-topic", Enabled = true };
        var alert = AlertDispatcher.ForIncident("My Page", new IncidentChange("inc_1", "detected", "Expected 200, received 503"));

        await dispatcher.SendAsync(channel, alert, CancellationToken.None);

        var (request, body) = Assert.Single(handler.Sent);
        Assert.Equal("https://ntfy.sh/my-topic", request.RequestUri?.ToString());
        Assert.Equal("Expected 200, received 503", body);
        Assert.Equal("My Page is down", request.Headers.GetValues("Title").Single());
        Assert.Equal("urgent", request.Headers.GetValues("Priority").Single());
    }

    [Fact]
    public async Task Ntfy_FullUrl_RecoveryIsDefaultPriority()
    {
        var (dispatcher, handler) = Create();
        var channel = new NotificationChannelEntity { Id = "c1", Type = "ntfy", Target = "https://ntfy.example.com/alerts", Enabled = true };
        var alert = AlertDispatcher.ForIncident("My Page", new IncidentChange("inc_1", "recovered", "Passing again"));

        await dispatcher.SendAsync(channel, alert, CancellationToken.None);

        var (request, _) = Assert.Single(handler.Sent);
        Assert.Equal("https://ntfy.example.com/alerts", request.RequestUri?.ToString());
        Assert.Equal("default", request.Headers.GetValues("Priority").Single());
    }

    [Fact]
    public async Task UnsupportedType_IsSkipped()
    {
        var (dispatcher, handler) = Create();
        var channel = new NotificationChannelEntity { Id = "c1", Type = "email", Target = "me@example.invalid", Enabled = true };

        await dispatcher.SendAsync(channel, new AlertMessage("t", "b", false, null), CancellationToken.None);

        Assert.Empty(handler.Sent);
    }

    [Fact]
    public async Task NtfyToken_IsSentToNtfySh_ButNeverToOtherHosts()
    {
        var (dispatcher, handler) = Create(ntfyToken: "tk_test");
        var alert = new AlertMessage("t", "b", false, null);

        await dispatcher.SendAsync(new NotificationChannelEntity { Type = "ntfy", Target = "my-topic" }, alert, CancellationToken.None);
        await dispatcher.SendAsync(new NotificationChannelEntity { Type = "ntfy", Target = "https://ntfy.example.com/t" }, alert, CancellationToken.None);

        Assert.Equal("Bearer tk_test", handler.Sent[0].Request.Headers.Authorization?.ToString());
        Assert.Null(handler.Sent[1].Request.Headers.Authorization);
    }
}
