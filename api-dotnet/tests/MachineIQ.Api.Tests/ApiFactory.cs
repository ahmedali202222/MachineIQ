using MachineIQ.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MachineIQ.Api.Tests;

/// <summary>
/// Runs the real API in memory against a fresh, empty database.
/// By default that's a SQLite file. Set MIQ_TEST_SQLSERVER to a SQL Server connection string
/// (CI does this) and the same tests run against SQL Server instead.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public FixedTimeProvider Time { get; } = new(TestClock.TuesdayMorning);

    private readonly string? _sqlServer = Environment.GetEnvironmentVariable("MIQ_TEST_SQLSERVER");
    private readonly string _name = $"machineiq_test_{Guid.NewGuid():N}";

    public bool OnSqlServer => !string.IsNullOrWhiteSpace(_sqlServer);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
        {
            // Swap the app's database for this test's own database.
            services.RemoveAll<DbContextOptions<MachineIqDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<MachineIqDbContext>>();
            services.AddDbContext<MachineIqDbContext>(o =>
            {
                if (OnSqlServer) o.UseSqlServer($"{_sqlServer};Database={_name}");
                else o.UseSqlite($"Data Source={Path.Combine(Path.GetTempPath(), _name + ".db")}");
            });

            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try
            {
                using var scope = Services.CreateScope();
                scope.ServiceProvider.GetRequiredService<MachineIqDbContext>().Database.EnsureDeleted();
            }
            catch (ObjectDisposedException)
            {
                // The host is already gone; nothing to clean up.
            }
        }
        base.Dispose(disposing);
    }
}
