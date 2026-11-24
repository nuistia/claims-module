using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.ReferenceData;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations.Claims;

/// <summary>Spec 9.2. One loss event per claim.</summary>
internal sealed class LossEventConfiguration : IEntityTypeConfiguration<LossEvent>
{
    public void Configure(EntityTypeBuilder<LossEvent> builder)
    {
        builder.ToTable("LossEvents", table =>
        {
            table.HasCheckConstraint("CK_LossEvents_EstimatedLossAmount", "[EstimatedLossAmount] IS NULL OR [EstimatedLossAmount] >= 0");
            table.HasCheckConstraint(
                "CK_LossEvents_EstimatedLossCurrency_Pair",
                "([EstimatedLossAmount] IS NULL AND [EstimatedLossCurrency] IS NULL) OR ([EstimatedLossAmount] IS NOT NULL AND [EstimatedLossCurrency] IS NOT NULL)");
            table.HasCurrencyCheck(nameof(LossEvent.EstimatedLossCurrency));
        });

        builder.HasGuidKey("LossEventId");

        builder.Property(l => l.LossDescription).IsRequired();
        builder.Property(l => l.LossLocation).HasMaxLength(LossEvent.LossLocationMaxLength);
        builder.Property(l => l.CauseOfLossCode).HasMaxLength(ColumnTypes.ShortCodeLength).IsRequired();
        builder.Property(l => l.EstimatedLossCurrency).IsCurrencyCode();
        builder.Property(l => l.PoliceReportNumber).HasMaxLength(LossEvent.PoliceReportNumberMaxLength);

        // Spec 9.2: "FK to CauseOfLossCodes.Code".
        builder.HasOne<CauseOfLossCode>()
            .WithMany()
            .HasForeignKey(l => l.CauseOfLossCode)
            .HasPrincipalKey(c => c.Code)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
