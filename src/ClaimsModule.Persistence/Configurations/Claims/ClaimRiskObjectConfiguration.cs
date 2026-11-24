using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations.Claims;

/// <summary>Spec 9.4. Assets affected by the loss.</summary>
internal sealed class ClaimRiskObjectConfiguration : IEntityTypeConfiguration<ClaimRiskObject>
{
    public void Configure(EntityTypeBuilder<ClaimRiskObject> builder)
    {
        builder.ToTable("ClaimRiskObjects", table =>
            table.HasEnumCheck<ClaimRiskObject, AssetType>(nameof(ClaimRiskObject.AssetType)));

        builder.HasGuidKey("ClaimRiskObjectId");

        builder.Property(r => r.AssetDescription).HasMaxLength(ClaimRiskObject.AssetDescriptionMaxLength).IsRequired();
        builder.Property(r => r.DamageDescription);
        builder.Property(r => r.AssetReference).HasMaxLength(ClaimRiskObject.AssetReferenceMaxLength);
        builder.Property(r => r.IsPrimary).HasDefaultValue(false);
    }
}
