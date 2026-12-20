using FilterHub.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Respawn;

namespace FilterHub.IntegrationTests.Infrastructure;

/// <summary>
/// Boots the real API against the SQL Server database FilterHub_Tests. The database is migrated once per
/// run with the same migrations as production; Respawn empties it between tests.
/// The connection string comes from testsettings.json or the ConnectionStrings__FilterHubTests variable (CI).
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SigningKey = "integration-tests-only-signing-key-0123456789";

    private Respawner? _respawner;

    public ApiFactory()
    {
        var config = new ConfigurationBuilder()
            .AddJsonFile("testsettings.json", optional: true)
            .AddEnvironmentVariables()
            .Build();
        ConnectionString = config.GetConnectionString("FilterHubTests")
            ?? throw new InvalidOperationException("Set ConnectionStrings:FilterHubTests in testsettings.json or ConnectionStrings__FilterHubTests.");
    }

    public string ConnectionString { get; }

    /// <summary>Uploads go to a temporary folder that is deleted after the run.</summary>
    public string MediaPath { get; } = Path.Combine(Path.GetTempPath(), $"filterhub-tests-{Guid.NewGuid():N}");

    /// <summary>High by default so ordinary tests never hit the login and order limiters.</summary>
    protected virtual int PermitLimit => 10_000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:FilterHub", ConnectionString);
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting("Media:RootPath", MediaPath);
        var limit = PermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture);
        builder.UseSetting("RateLimiting:Login:PermitLimit", limit);
        builder.UseSetting("RateLimiting:Orders:PermitLimit", limit);
    }

    public async ValueTask InitializeAsync()
    {
        using (var scope = Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        }

        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        _respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.SqlServer,
            TablesToIgnore = ["__EFMigrationsHistory"],
            WithReseed = true,
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (Directory.Exists(MediaPath))
        {
            Directory.Delete(MediaPath, recursive: true);
        }

        GC.SuppressFinalize(this);
    }

    public async Task ResetDatabaseAsync()
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await _respawner!.ResetAsync(connection);
    }
}

/// <summary>All integration tests share this collection, so they run sequentially against the one test database.</summary>
[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
