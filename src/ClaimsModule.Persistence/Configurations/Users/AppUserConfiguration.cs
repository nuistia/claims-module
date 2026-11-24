using ClaimsModule.Domain.Users;
using ClaimsModule.Domain.Users.Enums;
using ClaimsModule.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations.Users;

/// <summary>Seeded mock users (ARCHITECTURE.md, section 2.2): names, roles and test logins.</summary>
internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    private const int UserNameLength = 100;

    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.ToTable("AppUsers", table => table.HasEnumCheck<AppUser, UserRole>(nameof(AppUser.Role)));

        builder.HasGuidKey("AppUserId");

        builder.Property(u => u.UserName).HasMaxLength(UserNameLength).IsRequired();
        builder.Property(u => u.DisplayName).HasMaxLength(ColumnTypes.NameLength).IsRequired();
        builder.Property(u => u.Email).HasMaxLength(ColumnTypes.NameLength).IsRequired();
        builder.Property(u => u.IsActive).HasDefaultValue(false);

        builder.Property<Guid>(ShadowProperties.OrganizationEntityId);
        builder.HasIndex(ShadowProperties.OrganizationEntityId, nameof(AppUser.UserName)).IsUnique();

        builder.HasData(SeedData.Users.Select(u => new
        {
            u.Id,
            u.UserName,
            u.DisplayName,
            u.Email,
            u.Role,
            IsActive = true,
            OrganizationEntityId = SeedData.OrganizationEntityId,
            IsDeleted = false,
            CreatedAt = SeedData.SeededAt,
            UpdatedAt = (DateTimeOffset?)SeedData.SeededAt,
        }));
    }
}
