using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Reserves.Enums;

namespace ClaimsModule.Domain.Reserves;

/// <summary>
/// One reserve transaction, a row of the append-only <c>ReserveHistory</c> table (spec 9.6).
/// Its amount never changes after insert; only its approval and posting state move forward.
/// Part of the <see cref="ReserveComponent"/> aggregate.
/// </summary>
public sealed class ReserveTransaction : Entity
{
    public const int ChangeReasonMaxLength = 500;
    public const int RejectionReasonMaxLength = 500;
    public const int PostingJobIdMaxLength = 100;

    private ReserveTransaction()
    {
        // For EF Core.
    }

    private ReserveTransaction(
        Guid reserveComponentId,
        Guid claimId,
        int changeSequence,
        ReserveTransactionType transactionType,
        Money amount,
        string changeReason,
        RequiredAuthority requiredAuthority,
        Guid submittedByUserId,
        DateTimeOffset submittedAt)
    {
        ReserveComponentId = reserveComponentId;
        ClaimId = claimId;
        ChangeSequence = changeSequence;
        TransactionType = transactionType;
        Amount = amount.Amount;
        Currency = amount.Currency;
        ChangeReason = changeReason;
        RequiredAuthority = requiredAuthority;
        SubmittedByUserId = submittedByUserId;
        SubmittedAt = submittedAt;
        IdempotencyKey = PostingIdempotencyKey.Create(reserveComponentId, changeSequence);
        ApprovalStatus = ApprovalStatus.PendingApproval;
        PostingStatus = PostingStatus.NotApplicable;
    }

    public Guid ReserveComponentId { get; private set; }

    /// <summary>Copied from the component for query convenience (spec 9.6).</summary>
    public Guid ClaimId { get; private set; }

    /// <summary>Increases by one per transaction on a component, starting at 1.</summary>
    public int ChangeSequence { get; private set; }

    public ReserveTransactionType TransactionType { get; private set; }

    /// <summary>The change: positive increases the balance, negative decreases it.</summary>
    public decimal Amount { get; private set; }

    public string Currency { get; private set; } = null!;

    /// <summary>The balance before this transaction. Set when it is approved (null while pending).</summary>
    public decimal? PreviousBalance { get; private set; }

    /// <summary>The balance after this transaction. Set when it is approved (null while pending).</summary>
    public decimal? NewBalance { get; private set; }

    public string ChangeReason { get; private set; } = null!;

    public RequiredAuthority RequiredAuthority { get; private set; }

    public ApprovalStatus ApprovalStatus { get; private set; }

    public Guid SubmittedByUserId { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }

    public Guid? ApprovedByUserId { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public Guid? RejectedByUserId { get; private set; }

    public DateTimeOffset? RejectedAt { get; private set; }

    public string? RejectionReason { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public PostingStatus PostingStatus { get; private set; }

    /// <summary>The Hangfire job id of the latest posting attempt.</summary>
    public string? PostingJobId { get; private set; }

    public DateTimeOffset? PostedAt { get; private set; }

    public string IdempotencyKey { get; private set; } = null!;

    public Money AmountAsMoney => new(Amount, Currency);

    /// <summary>True when the transaction counts towards the balance.</summary>
    public bool IsApproved => ApprovalStatus is ApprovalStatus.AutoApproved or ApprovalStatus.Approved;

    internal static ReserveTransaction Create(
        Guid reserveComponentId,
        Guid claimId,
        int changeSequence,
        ReserveTransactionType transactionType,
        Money amount,
        string changeReason,
        RequiredAuthority requiredAuthority,
        Guid submittedByUserId,
        DateTimeOffset submittedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(changeReason);

        return new ReserveTransaction(
            reserveComponentId,
            claimId,
            changeSequence,
            transactionType,
            amount,
            changeReason.Trim(),
            requiredAuthority,
            submittedByUserId,
            submittedAt);
    }
}
