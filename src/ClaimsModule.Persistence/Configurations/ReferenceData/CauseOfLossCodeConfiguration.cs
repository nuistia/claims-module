using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.ReferenceData.Enums;
using ClaimsModule.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations.ReferenceData;

/// <summary>Spec 9.9. Cause of loss codes, seeded with the ten codes from spec 5.6.</summary>
internal sealed class CauseOfLossCodeConfiguration : IEntityTypeConfiguration<CauseOfLossCode>
{
    private const int DescriptionLength = 500;

    public void Configure(EntityTypeBuilder<CauseOfLossCode> builder)
    {
        builder.ToTable("CauseOfLossCodes", table =>
            table.HasEnumCheck<CauseOfLossCode, PerilCategory>(nameof(CauseOfLossCode.PerilCategory)));

        builder.HasGuidKey("CauseOfLossCodeId");

        // Spec 9.9: "Unique code". An alternate key, because LossEvents reference it by code (spec 9.2).
        builder.Property(c => c.Code).HasMaxLength(ColumnTypes.ShortCodeLength).IsRequired();
        builder.HasAlternateKey(c => c.Code);

        builder.Property(c => c.Name).HasMaxLength(ColumnTypes.NameLength).IsRequired();
        builder.Property(c => c.Description).HasMaxLength(DescriptionLength);
        builder.Property(c => c.IsActive).HasDefaultValue(false);

        builder.HasData(SeedData.CauseOfLossCodes.Select(c => new
        {
            c.Id,
            c.Code,
            c.Name,
            c.PerilCategory,
            c.Description,
            c.SortOrder,
            IsActive = true,
            OrganizationEntityId = SeedData.OrganizationEntityId,
            IsDeleted = false,
            CreatedAt = SeedData.SeededAt,
            UpdatedAt = (DateTimeOffset?)SeedData.SeededAt,
        }));
    }
}
