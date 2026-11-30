using ClaimsModule.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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

    public async Task InitializeAsync()
    {
        await _database.StartAsync();

        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ClaimsDbContext>().Database.MigrateAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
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
    }
}
