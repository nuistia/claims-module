using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.ReferenceData.Enums;
using ClaimsModule.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations.ReferenceData;

/// <summary>Spec 9.10. Simulated policies, seeded with the rows from spec 5.5.</summary>
internal sealed class PolicyConfiguration : IEntityTypeConfiguration<Policy>
{
    public void Configure(EntityTypeBuilder<Policy> builder)
    {
        builder.ToTable("Policies", table =>
        {
            table.HasEnumCheck<Policy, PolicyStatus>(nameof(Policy.Status));
            table.HasCheckConstraint("CK_Policies_Dates", "[ExpirationDate] >= [EffectiveDate]");
        });

        builder.HasGuidKey("PolicyId");

        builder.Property(p => p.PolicyNumber).HasMaxLength(ColumnTypes.ShortCodeLength).IsRequired();
        builder.Property(p => p.ClientName).HasMaxLength(ColumnTypes.NameLength).IsRequired();

        // A JSON array in NVARCHAR(MAX), as an EF Core primitive collection (decisions.md D6).
        builder.PrimitiveCollection(p => p.CoverageTypes).IsRequired();

        builder.Property<Guid>(ShadowProperties.OrganizationEntityId);
        builder.HasIndex(ShadowProperties.OrganizationEntityId, nameof(Policy.PolicyNumber)).IsUnique();

        builder.HasData(SeedData.Policies.Select(p => new
        {
            p.Id,
            p.PolicyNumber,
            p.ClientName,
            p.EffectiveDate,
            p.ExpirationDate,
            p.Status,
            CoverageTypes = p.CoverageTypes.ToList(),
            OrganizationEntityId = SeedData.OrganizationEntityId,
            IsDeleted = false,
            CreatedAt = SeedData.SeededAt,
            UpdatedAt = (DateTimeOffset?)SeedData.SeededAt,
        }));
    }
}
