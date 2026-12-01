using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Users.Enums;
using ClaimsModule.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace ClaimsModule.Persistence.DesignTime;

/// <summary>
/// Lets <c>dotnet ef</c> create the context without starting the API. The connection string
/// <c>ConnectionStrings:ClaimsDb</c> is read the same way the API reads it: from user secrets (local development,
/// same <c>UserSecretsId</c> as the API) or from the <c>ConnectionStrings__ClaimsDb</c> environment variable
/// (CI and deployment), which wins when both are set.
/// </summary>
internal sealed class ClaimsDbContextFactory : IDesignTimeDbContextFactory<ClaimsDbContext>
{
    public ClaimsDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets<ClaimsDbContextFactory>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        string connectionString = configuration.GetConnectionString(DependencyInjection.ConnectionStringName)
            ?? throw new InvalidOperationException(
                $"Connection string '{DependencyInjection.ConnectionStringName}' is not configured. Set it with " +
                $"`dotnet user-secrets set \"ConnectionStrings:{DependencyInjection.ConnectionStringName}\" \"<connection string>\" " +
                $"--project src/ClaimsModule.API`, or the ConnectionStrings__{DependencyInjection.ConnectionStringName} environment variable.");

        var options = new DbContextOptionsBuilder<ClaimsDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new ClaimsDbContext(options, new SeedOrganizationUser());
    }

    /// <summary>Design-time tools act as the seeded organisation; they never read tenant data.</summary>
    private sealed class SeedOrganizationUser : ICurrentUser
    {
        public Guid? UserId => null;

        public UserRole? Role => null;

        public Guid OrganizationEntityId => SeedData.OrganizationEntityId;
    }
}
