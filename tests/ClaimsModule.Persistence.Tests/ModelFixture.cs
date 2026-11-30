using ClaimsModule.Application.Abstractions;
using ClaimsModule.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Persistence.Tests;

/// <summary>
/// Builds the EF Core model with the SQL Server provider. Building the model never opens a connection,
/// so these tests need no database.
/// </summary>
internal static class ModelFixture
{
    public static ClaimsDbContext CreateContext() =>
        new(
            new DbContextOptionsBuilder<ClaimsDbContext>().UseSqlServer("Server=unused;Database=unused").Options,
            new SeedOrganizationUser());

    /// <summary>The design-time model keeps the seed data (<c>HasData</c>), which the runtime model drops.</summary>
    public static IModel DesignTimeModel()
    {
        using var context = CreateContext();
        return context.GetService<IDesignTimeModel>().Model;
    }

    private sealed class SeedOrganizationUser : ICurrentUser
    {
        public Guid? UserId => null;

        public UserRole? Role => null;

        public Guid OrganizationEntityId => SeedData.OrganizationEntityId;
    }
}
