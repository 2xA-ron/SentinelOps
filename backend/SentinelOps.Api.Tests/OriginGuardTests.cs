using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SentinelOps.Api.Data;

namespace SentinelOps.Api.Tests;

public class OriginGuardTests : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly HttpClient _client;

    public OriginGuardTests(WebApplicationFactory<Program> factory)
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _client = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ORIGIN_SECRET", "origin-test-secret");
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

    private Task<HttpResponseMessage> Get(string path, string? secret)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (secret is not null) request.Headers.Add("X-Origin-Secret", secret);
        return _client.SendAsync(request);
    }

    [Theory]
    [InlineData("/api/monitors")]
    [InlineData("/api/agents")]
    [InlineData("/api/settings")]
    [InlineData("/swagger/index.html")]
    public async Task GuardedPaths_RejectMissingOrWrongSecret(string path)
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(path, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(path, "wrong")).StatusCode);
    }

    [Fact]
    public async Task CorrectSecret_IsAllowedThrough()
    {
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/monitors", "origin-test-secret")).StatusCode);
    }

    [Theory]
    [InlineData("/health", HttpStatusCode.OK)]
    [InlineData("/", HttpStatusCode.OK)]
    // Exempt from the origin guard, but still behind their own X-Agent-Secret check.
    [InlineData("/api/agents/heartbeat", HttpStatusCode.Unauthorized)]
    [InlineData("/internal/tick", HttpStatusCode.Unauthorized)]
    public async Task ExemptPaths_SkipOriginGuard(string path, HttpStatusCode expected)
    {
        var method = path.StartsWith("/api/agents") || path.StartsWith("/internal") ? HttpMethod.Post : HttpMethod.Get;
        var request = new HttpRequestMessage(method, path)
        {
            Content = method == HttpMethod.Post ? new StringContent("{}", System.Text.Encoding.UTF8, "application/json") : null,
        };
        Assert.Equal(expected, (await _client.SendAsync(request)).StatusCode);
    }
}
