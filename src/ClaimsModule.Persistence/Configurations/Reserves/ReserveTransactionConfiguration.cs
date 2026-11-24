using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations.Reserves;

/// <summary>
/// Spec 9.6. The append-only reserve history; the entity is named ReserveTransaction (ARCHITECTURE.md, section 2.2).
/// </summary>
internal sealed class ReserveTransactionConfiguration : IEntityTypeConfiguration<ReserveTransaction>
{
    private const int IdempotencyKeyLength = 200;

    public void Configure(EntityTypeBuilder<ReserveTransaction> builder)
    {
        builder.ToTable("ReserveHistory", table =>
        {
            table.HasEnumCheck<ReserveTransaction, ReserveTransactionType>(nameof(ReserveTransaction.TransactionType));
            table.HasEnumCheck<ReserveTransaction, RequiredAuthority>(nameof(ReserveTransaction.RequiredAuthority));
            table.HasEnumCheck<ReserveTransaction, ApprovalStatus>(nameof(ReserveTransaction.ApprovalStatus));
            table.HasEnumCheck<ReserveTransaction, PostingStatus>(nameof(ReserveTransaction.PostingStatus));
            table.HasCurrencyCheck(nameof(ReserveTransaction.Currency));
            table.HasCheckConstraint("CK_ReserveHistory_ChangeSequence", "[ChangeSequence] >= 1");
        });

        builder.HasGuidKey("ReserveHistoryId");

        builder.Property(t => t.Currency).IsCurrencyCode().IsRequired();
        builder.Property(t => t.ChangeReason).HasMaxLength(ReserveTransaction.ChangeReasonMaxLength).IsRequired();
        builder.Property(t => t.RejectionReason).HasMaxLength(ReserveTransaction.RejectionReasonMaxLength);
        builder.Property(t => t.PostingJobId).HasMaxLength(ReserveTransaction.PostingJobIdMaxLength);
        builder.Property(t => t.IdempotencyKey).HasMaxLength(IdempotencyKeyLength).IsRequired();

        // Spec 9.6: ClaimId is denormalised for queries. Restrict avoids a second cascade path from Claims.
        builder.HasOne<Claim>()
            .WithMany()
            .HasForeignKey(t => t.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);

        // The GL job's key (spec 7) and the per-component sequence (ARCHITECTURE.md, section 4.5).
        builder.HasIndex(t => t.IdempotencyKey).IsUnique();
        builder.HasIndex(t => new { t.ReserveComponentId, t.ChangeSequence }).IsUnique();

        builder.Ignore(t => t.AmountAsMoney);
        builder.Ignore(t => t.IsApproved);
    }
}
