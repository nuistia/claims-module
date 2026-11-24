using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations.Reserves;

/// <summary>Spec 9.5. The ReserveComponent aggregate root: one per component type per claim.</summary>
internal sealed class ReserveComponentConfiguration : IEntityTypeConfiguration<ReserveComponent>
{
    public void Configure(EntityTypeBuilder<ReserveComponent> builder)
    {
        builder.ToTable("ClaimReserveComponents", table =>
        {
            table.HasEnumCheck<ReserveComponent, ReserveComponentType>("Component");
            table.HasEnumCheck<ReserveComponent, ReserveComponentStatus>(nameof(ReserveComponent.Status));
            table.HasCurrencyCheck(nameof(ReserveComponent.Currency));

            // Only SubrogationRecoverable may go negative (spec 6; decisions.md T4).
            table.HasCheckConstraint(
                "CK_ClaimReserveComponents_CurrentAmount",
                "[Component] = N'SubrogationRecoverable' OR [CurrentAmount] >= 0");
            table.HasCheckConstraint("CK_ClaimReserveComponents_NextChangeSequence", "[NextChangeSequence] >= 1");
        });

        builder.HasGuidKey("ReserveComponentId");
        builder.HasRowVersion();

        // Spec 9.5 names the column "Component".
        builder.Property(r => r.ComponentType).HasColumnName("Component");
        builder.Property(r => r.Currency).IsCurrencyCode().IsRequired();
        builder.Property(r => r.Notes);

        builder.HasOne<Claim>()
            .WithMany()
            .HasForeignKey(r => r.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(r => r.Transactions)
            .WithOne()
            .HasForeignKey(t => t.ReserveComponentId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(r => r.Transactions).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(r => new { r.ClaimId, r.ComponentType }).IsUnique();

        builder.Ignore(r => r.CurrentBalance);
        builder.Ignore(r => r.MayGoNegative);
    }
}
