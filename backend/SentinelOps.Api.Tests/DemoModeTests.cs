using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using SentinelOps.Api.Data;
using SentinelOps.Api.Services;

namespace SentinelOps.Api.Tests;

public class DemoModeTests : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly HttpClient _client;

    public DemoModeTests(WebApplicationFactory<Program> factory)
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _client = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("DEMO_MODE", "true");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));

                using var scope = services.BuildServiceProvider().CreateScope();
                scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
            });
        }).CreateClient();
    }

    public void Dispose()
    {
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    private static MonitorInput Input(string url) => new(
        "Target", url, "GET", [200], 60, 5000, new Dictionary<string, string>(), null, ["local"], [], [], [], true);

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("http://10.0.0.5/health")]
    [InlineData("http://localhost.evil.test/")]
    [InlineData("file:///etc/passwd")]
    public async Task CreateMonitor_RejectsTargetsOutsideTheAllowlist(string url)
    {
        var response = await _client.PostAsJsonAsync("/api/monitors", Input(url));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await _client.GetFromJsonAsync<MonitorStatusInfo[]>("/api/monitors") ?? []);
    }

    [Fact]
    public async Task CreateMonitor_AcceptsLoopbackTargets()
    {
        var response = await _client.PostAsJsonAsync("/api/monitors", Input("http://localhost:8099/healthy"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task UpdateMonitor_CannotRetargetToAnExternalHost()
    {
        var created = await (await _client.PostAsJsonAsync("/api/monitors", Input("http://127.0.0.1:8099/healthy")))
            .Content.ReadFromJsonAsync<MonitorStatusInfo>();

        var response = await _client.PutAsJsonAsync($"/api/monitors/{created!.Id}", Input("https://example.com"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Seed_CreatesOnlyLocalTargets()
    {
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsync("/api/demo/seed", null)).StatusCode);

        var monitors = await _client.GetFromJsonAsync<MonitorStatusInfo[]>("/api/monitors");
        Assert.NotEmpty(monitors!);
        Assert.All(monitors!, m => Assert.StartsWith("http://localhost:8099/", m.Url));
    }

    [Fact]
    public void AllowedHosts_DefaultToLoopbackAndHonourOverrides()
    {
        var none = new ConfigurationBuilder().Build();
        var extended = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["DEMO_ALLOWED_HOSTS"] = "demo-target, other" })
            .Build();

        Assert.False(DemoMode.IsHostAllowed("demo-target", DemoMode.AllowedHosts(none)));
        Assert.True(DemoMode.IsHostAllowed("DEMO-TARGET", DemoMode.AllowedHosts(extended)));
        Assert.True(DemoMode.IsHostAllowed("localhost", DemoMode.AllowedHosts(none)));
    }

    [Theory]
    [InlineData("Host=localhost;Database=d;Username=u;Password=p", null)]
    [InlineData("Host=postgres;Database=d;Username=u;Password=p", "redis:6379")]
    public void AssertLocalInfrastructure_AcceptsLocalHosts(string connectionString, string? redis) =>
        DemoMode.AssertLocalInfrastructure(connectionString, redis);

    [Theory]
    [InlineData("Host=db.internal.example;Database=d;Username=u;Password=p", null)]
    [InlineData("Host=localhost;Database=d;Username=u;Password=p", "cache.internal.example:6379")]
    public void AssertLocalInfrastructure_RefusesRemoteHosts(string connectionString, string? redis) =>
        Assert.Throws<InvalidOperationException>(() => DemoMode.AssertLocalInfrastructure(connectionString, redis));

    [Theory]
    [InlineData("localhost:6379,remote-cache.internal.example:6379")]
    [InlineData("redis:6379,ssl=true,10.1.2.3:6380")]
    [InlineData("[2001:db8::1]:6379")]
    public void AssertLocalInfrastructure_ChecksEveryRedisEndpoint(string redis) =>
        Assert.Throws<InvalidOperationException>(() =>
            DemoMode.AssertLocalInfrastructure("Host=localhost;Database=d;Username=u;Password=p", redis));

    [Theory]
    [InlineData("localhost:6379,password=secret,ssl=false")]
    [InlineData("redis:6379,localhost:6380")]
    [InlineData("[::1]:6379")]
    public void AssertLocalInfrastructure_AcceptsLocalRedisEndpointsAndIgnoresOptions(string redis) =>
        DemoMode.AssertLocalInfrastructure("Host=localhost;Database=d;Username=u;Password=p", redis);

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("false", false)]
    [InlineData("0", false)]
    [InlineData("true", true)]
    [InlineData("TRUE", true)]
    [InlineData(" 1 ", true)]
    [InlineData("yes", true)]
    [InlineData("on", true)]
    public void IsEnabled_ParsesKnownValues(string? value, bool expected) =>
        Assert.Equal(expected, DemoMode.IsEnabled(value));

    [Theory]
    [InlineData("tru")]
    [InlineData("enabled")]
    [InlineData("demo")]
    public void IsEnabled_RefusesUnrecognisedValuesInsteadOfFailingOpen(string value) =>
        Assert.Throws<InvalidOperationException>(() => DemoMode.IsEnabled(value));

    [Fact]
    public async Task GuardedHandler_BlocksConnectionsToDisallowedHosts()
    {
        using var client = new HttpClient(DemoMode.CreateGuardedHandler(["localhost"]));

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("http://example.invalid/"));
    }

    [Fact]
    public async Task Dispatcher_SuppressesDeliveryInDemoMode()
    {
        var handler = new CountingHandler();
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["DEMO_MODE"] = "true" })
            .Build();
        var dispatcher = new AlertDispatcher(new StubFactory(handler), config, NullLogger<AlertDispatcher>.Instance);
        var channel = new NotificationChannelEntity { Id = "c1", Type = "webhook", Target = "https://hooks.example.invalid/x", Enabled = true };

        await dispatcher.SendAsync(channel, new AlertMessage("t", "b", true, null), CancellationToken.None);

        Assert.Equal(0, handler.Calls);
    }

    private sealed class CountingHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
