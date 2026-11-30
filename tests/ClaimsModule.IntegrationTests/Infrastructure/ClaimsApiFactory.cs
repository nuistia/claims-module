using ClaimsModule.Persistence;
using Hangfire;
using Hangfire.AspNetCore;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Testcontainers.MsSql;

namespace ClaimsModule.IntegrationTests.Infrastructure;

/// <summary>
/// Starts one throwaway SQL Server 2022 container per test run (Testcontainers), applies the real migrations to it
/// (trigger, RCSI and seed data included) and runs the API in memory against it. Needs Docker.
/// </summary>
public sealed class ClaimsApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    /// <summary>Test-only key; the real one comes from user secrets or the Azure app setting.</summary>
    public const string TestSigningKey = "integration-tests-signing-key-0123456789";

    // Same image as docker-compose.yml, so tests and local development run the same SQL Server build.
    private readonly MsSqlContainer _database =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-CU28-ubuntu-22.04").Build();

    /// <summary>Uploaded files go to a temporary folder (local storage provider), removed when the run ends.</summary>
    public string StorageRoot { get; } = Path.Combine(Path.GetTempPath(), "claims-module-tests", Guid.NewGuid().ToString("N"));

    public async Task InitializeAsync()
    {
        await _database.StartAsync();

        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ClaimsDbContext>().Database.MigrateAsync();

        // The API's Hangfire storage first met the database before the migrations created it, so the Hangfire schema
        // is installed here. In Azure the database exists before the API starts, and Hangfire installs it itself.
        await using var connection = new SqlConnection(ConnectionString());
        SqlServerObjectsInstaller.Install(connection);
    }

    /// <summary>
    /// Hangfire keeps its storage and log provider in static configuration. A host made with <c>WithWebHostBuilder</c>
    /// replaces them with its own and leaves them pointing at its disposed services, so a test that starts one calls
    /// this afterwards to point Hangfire back at this host.
    /// </summary>
    public void RestoreHangfireGlobals() =>
        GlobalConfiguration.Configuration
            .UseStorage(Services.GetRequiredService<JobStorage>())
            .UseLogProvider(new AspNetCoreLogProvider(Services.GetRequiredService<ILoggerFactory>()));

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();

        if (Directory.Exists(StorageRoot))
        {
            Directory.Delete(StorageRoot, recursive: true);
        }
    }

    /// <summary>
    /// The container's connection string points at <c>master</c>; the migrations need a database of their own
    /// (the RCSI migration can't alter a system database), so EF creates <c>ClaimsModule</c> on the first migrate.
    /// </summary>
    private string ConnectionString() =>
        new SqlConnectionStringBuilder(_database.GetConnectionString()) { InitialCatalog = "ClaimsModule" }.ConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:ClaimsDb", ConnectionString());
        builder.UseSetting("Jwt:SigningKey", TestSigningKey);
        builder.UseSetting("StorageProvider", "LocalFileSystem");
        builder.UseSetting("LocalFileStorage:RootPath", StorageRoot);

        // No Hangfire server: jobs are queued in the test database, and each test runs the ones it checks itself.
        builder.UseSetting("Hangfire:ServerEnabled", bool.FalseString);
    }
}
