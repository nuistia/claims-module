using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Users.Enums;
using ClaimsModule.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations.Claims;

/// <summary>The allowed status transitions and the role each needs (ARCHITECTURE.md, section 4.3; decisions.md A9).</summary>
internal sealed class ClaimStatusTransitionConfiguration : IEntityTypeConfiguration<ClaimStatusTransition>
{
    public void Configure(EntityTypeBuilder<ClaimStatusTransition> builder)
    {
        builder.ToTable("ClaimStatusTransitions", table =>
        {
            table.HasEnumCheck<ClaimStatusTransition, ClaimStatus>(nameof(ClaimStatusTransition.FromStatus));
            table.HasEnumCheck<ClaimStatusTransition, ClaimStatus>(nameof(ClaimStatusTransition.ToStatus));
            table.HasEnumCheck<ClaimStatusTransition, UserRole>(nameof(ClaimStatusTransition.RequiredRole));
            table.HasCheckConstraint("CK_ClaimStatusTransitions_Change", "[FromStatus] <> [ToStatus]");
        });

        builder.HasGuidKey("ClaimStatusTransitionId");

        builder.Property<Guid>(ShadowProperties.OrganizationEntityId);
        builder.HasIndex(
                ShadowProperties.OrganizationEntityId,
                nameof(ClaimStatusTransition.FromStatus),
                nameof(ClaimStatusTransition.ToStatus))
            .IsUnique();

        builder.HasData(SeedData.ClaimStatusTransitions.Select(t => new
        {
            t.Id,
            t.FromStatus,
            t.ToStatus,
            t.RequiredRole,
            OrganizationEntityId = SeedData.OrganizationEntityId,
            IsDeleted = false,
            CreatedAt = SeedData.SeededAt,
            UpdatedAt = (DateTimeOffset?)SeedData.SeededAt,
        }));
    }
}
