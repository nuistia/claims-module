using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations.Claims;

/// <summary>Spec 9.1. The Claim aggregate root and the relationships to the entities it owns.</summary>
internal sealed class ClaimConfiguration : IEntityTypeConfiguration<Claim>
{
    public void Configure(EntityTypeBuilder<Claim> builder)
    {
        builder.ToTable("Claims", table =>
        {
            table.HasEnumCheck<Claim, ClaimStatus>(nameof(Claim.Status));
            table.HasEnumCheck<Claim, ClaimSeverity>(nameof(Claim.Severity));
            table.HasCheckConstraint("CK_Claims_ReserveVersion", "[ReserveVersion] >= 0");
        });

        builder.HasGuidKey("ClaimId");
        builder.HasRowVersion();

        builder.Property(c => c.ClaimNumber)
            .HasConversion(number => number.Value, value => ClaimNumber.Parse(value))
            .HasMaxLength(ClaimNumber.MaxLength)
            .IsRequired();

        builder.Property(c => c.PolicyNumber).HasMaxLength(Claim.PolicyNumberMaxLength);
        builder.Property(c => c.ClientName).HasMaxLength(Claim.ClientNameMaxLength);
        builder.Property(c => c.ClosureReason).HasMaxLength(Claim.ClosureReasonMaxLength);
        builder.Property(c => c.Notes);
        builder.Property(c => c.ReserveLimitOverride).HasDefaultValue(false);

        // Raised on every reserve change, so concurrent reserve work on one claim conflicts through RowVer
        // (decisions.md A2, T1).
        builder.Property(c => c.ReserveVersion).HasDefaultValue(0);

        builder.HasOne<Policy>()
            .WithMany()
            .HasForeignKey(c => c.PolicyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(c => c.AssignedHandlerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(c => c.LossEvent)
            .WithOne()
            .HasForeignKey<LossEvent>(l => l.ClaimId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(c => c.Parties)
            .WithOne()
            .HasForeignKey(p => p.ClaimId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.Parties).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(c => c.RiskObjects)
            .WithOne()
            .HasForeignKey(r => r.ClaimId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.RiskObjects).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(c => c.ValidationIssues)
            .WithOne()
            .HasForeignKey(i => i.ClaimId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(c => c.ValidationIssues).UsePropertyAccessMode(PropertyAccessMode.Field);

        // BR-C-04: unique per organisation. Shadow columns used in indexes are declared here first;
        // ClaimsDbContext adds the rest of the cross-cutting columns after the configurations run.
        builder.Property<Guid>(ShadowProperties.OrganizationEntityId);
        builder.Property<DateTimeOffset?>(ShadowProperties.UpdatedAt);
        builder.HasIndex(ShadowProperties.OrganizationEntityId, nameof(Claim.ClaimNumber)).IsUnique();

        // The SLA scan (ARCHITECTURE.md, section 4.6).
        builder.HasIndex(nameof(Claim.Status), ShadowProperties.UpdatedAt);
    }
}
