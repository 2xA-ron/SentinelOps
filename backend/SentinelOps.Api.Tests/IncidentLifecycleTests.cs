using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SentinelOps.Api.Data;
using SentinelOps.Api.Services;

namespace SentinelOps.Api.Tests;

public class IncidentLifecycleTests : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly IServiceProvider _services;

    public IncidentLifecycleTests(WebApplicationFactory<Program> factory)
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var customFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.AddDbContext<AppDbContext>(options => options
                    .UseSqlite(_connection)
                    .ReplaceService<Microsoft.EntityFrameworkCore.Infrastructure.IModelCustomizer, SqliteModelCustomizer>());

                using var scope = services.BuildServiceProvider().CreateScope();
                scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
            });
        });
        _services = customFactory.Services;
    }

    public void Dispose()
    {
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task FailuresOpenIncident_RecoveryMonitors_ThenAutoResolvesAfterGracePeriod()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var coordinator = scope.ServiceProvider.GetRequiredService<CheckCoordinator>();
        // No channels, so the alert step is a no-op instead of real HTTP.
        db.NotificationChannels.RemoveRange(db.NotificationChannels);
        db.Monitors.Add(new MonitorEntity { Id = "mon_1", Name = "Site", Url = "https://example.invalid", Regions = ["test"] });
        await db.SaveChangesAsync();

        Task Record(bool success) => coordinator.RecordResultAsync(
            db, "mon_1", "test", success, success ? 200 : 503, 100, success ? null : "status_mismatch", success ? null : "503", CancellationToken.None);

        for (var i = 0; i < CheckCoordinator.ConsecutiveFailuresForDown; i++) await Record(false);
        var monitor = await db.Monitors.SingleAsync();
        Assert.NotNull(monitor.LastCheckAt);
        var incident = await db.Incidents.SingleAsync();
        Assert.Equal("open", incident.State);

        await Record(true);
        Assert.Equal("monitoring", incident.State);

        // Still inside the grace period: stays in monitoring.
        await Record(true);
        Assert.Equal("monitoring", incident.State);

        // Backdate the recovery past the grace period; the next healthy check resolves it.
        var recovered = await db.IncidentEvents.SingleAsync(e => e.Type == "recovered");
        recovered.Timestamp -= CheckCoordinator.RecoveryGracePeriod;
        await db.SaveChangesAsync();

        await Record(true);
        Assert.Equal("resolved", incident.State);
        Assert.NotNull(incident.ResolvedAt);
        Assert.Null(monitor.OpenIncidentId);

        // A new outage opens a fresh incident rather than reusing the resolved one.
        for (var i = 0; i < CheckCoordinator.ConsecutiveFailuresForDown; i++) await Record(false);
        Assert.Equal(2, await db.Incidents.CountAsync());
    }
}
