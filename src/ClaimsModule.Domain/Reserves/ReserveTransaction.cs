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

    /// <summary>True while the transaction waits for approval; only then can it be approved, rejected or retracted.</summary>
    public bool IsPending => ApprovalStatus == ApprovalStatus.PendingApproval;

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

    /// <summary>Approves the transaction on submission (within the auto-approval limit) and queues it for posting.</summary>
    internal void AutoApprove(decimal previousBalance, DateTimeOffset now)
    {
        ApprovalStatus = ApprovalStatus.AutoApproved;
        ApprovedAt = now;
        SetBalancesAndQueuePosting(previousBalance);
    }

    /// <summary>Approves a pending transaction and queues it for posting. The balances are those at approval time.</summary>
    internal void Approve(Guid approverUserId, decimal previousBalance, DateTimeOffset now)
    {
        ApprovalStatus = ApprovalStatus.Approved;
        ApprovedByUserId = approverUserId;
        ApprovedAt = now;
        SetBalancesAndQueuePosting(previousBalance);
    }

    /// <summary>Rejects a pending transaction. It stays in the history with its reason (BR-R-04).</summary>
    internal void Reject(Guid rejectedByUserId, string reason, DateTimeOffset now)
    {
        ApprovalStatus = ApprovalStatus.Rejected;
        RejectedByUserId = rejectedByUserId;
        RejectedAt = now;
        RejectionReason = reason;
    }

    /// <summary>The submitter retracted the pending transaction (spec 6.4).</summary>
    internal void Cancel(DateTimeOffset now)
    {
        ApprovalStatus = ApprovalStatus.Cancelled;
        CancelledAt = now;
    }

    /// <summary>A failed posting is queued again; the job's conditional update only posts a Pending transaction.</summary>
    internal void QueuePostingAgain() => PostingStatus = PostingStatus.Pending;

    private void SetBalancesAndQueuePosting(decimal previousBalance)
    {
        PreviousBalance = previousBalance;
        NewBalance = previousBalance + Amount;
        PostingStatus = PostingStatus.Pending;
    }
}
