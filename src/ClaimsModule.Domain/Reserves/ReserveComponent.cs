using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Reserves.Enums;
using ClaimsModule.Domain.Reserves.Events;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Domain.Reserves;

/// <summary>
/// A reserve component of a claim, for example its Indemnity reserve (spec 9.5). Aggregate root of its
/// transactions; one component per type per claim.
/// </summary>
/// <remarks>
/// <para>
/// Reserves are event-sourced (spec 6.6): every change is a new <see cref="ReserveTransaction"/>, and amounts are
/// never updated. <see cref="CurrentAmount"/> is a cached sum of the approved transactions, kept in step here.
/// </para>
/// <para>
/// Every change also calls <see cref="Claim.RecordReserveChange"/>, so the claim's row version moves in the same
/// transaction and concurrent reserve changes or status changes on the claim conflict (decisions.md T1, B17).
/// The claim-wide facts (its lock, policy, override flag and approved total) are why the claim is passed in.
/// </para>
/// </remarks>
public sealed class ReserveComponent : AggregateRoot
{
    private readonly List<ReserveTransaction> _transactions = [];

    private ReserveComponent()
    {
        // For EF Core.
    }

    private ReserveComponent(Guid claimId, ReserveComponentType componentType, string currency)
    {
        ClaimId = claimId;
        ComponentType = componentType;
        Currency = currency;
        CurrentAmount = 0m;
        Status = ReserveComponentStatus.Active;
        NextChangeSequence = 1;
    }

    public Guid ClaimId { get; private set; }

    public ReserveComponentType ComponentType { get; private set; }

    public string Currency { get; private set; } = null!;

    /// <summary>Sum of the AutoApproved and Approved transactions.</summary>
    public decimal CurrentAmount { get; private set; }

    public ReserveComponentStatus Status { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>The change sequence the next transaction gets.</summary>
    public int NextChangeSequence { get; private set; }

    public IReadOnlyCollection<ReserveTransaction> Transactions => _transactions.AsReadOnly();

    public Money CurrentBalance => new(CurrentAmount, Currency);

    /// <summary>Only SubrogationRecoverable may have a negative balance (BR-R-01).</summary>
    public bool MayGoNegative => ComponentType == ReserveComponentType.SubrogationRecoverable;

    public static ReserveComponent Create(Guid claimId, ReserveComponentType componentType, string currency = Money.DefaultCurrency)
    {
        if (claimId == Guid.Empty)
        {
            throw new ArgumentException("A reserve component needs a claim.", nameof(claimId));
        }

        // Validates the currency code.
        _ = Money.Zero(currency);

        return new ReserveComponent(claimId, componentType, currency);
    }

    /// <summary>Takes the next change sequence. Used when a transaction is added.</summary>
    private int TakeNextChangeSequence() => NextChangeSequence++;

    /// <summary>
    /// Submits an Add or Adjust transaction (spec 6.3, 6.4). Within the auto-approval limit it is approved at once and
    /// queued for GL posting; above it, it waits for a Supervisor or Manager.
    /// </summary>
    /// <param name="claim">The claim this component belongs to.</param>
    /// <param name="type"><see cref="ReserveTransactionType.Add"/> or <see cref="ReserveTransactionType.Adjust"/>; use <see cref="SubmitReversal"/> for a reversal.</param>
    /// <param name="amount">
    /// The change. An Add must be above zero, except on SubrogationRecoverable (BR-R-01). An Adjust may be negative while
    /// the balance stays at or above zero (decisions.md B5). Zero is never allowed.
    /// </param>
    /// <param name="changeReason">Why the reserve changes; required, at most <see cref="ReserveTransaction.ChangeReasonMaxLength"/> characters.</param>
    /// <param name="submittedByUserId">The submitter.</param>
    /// <param name="approvedClaimTotal">
    /// The claim's approved total now: the sum of the current amounts of its Indemnity, Expense and ALAE components
    /// (BR-R-05, decisions.md B6). Read by the command handler.
    /// </param>
    /// <param name="policy">The authority limits.</param>
    /// <param name="now">The current time (UTC).</param>
    public Result<ReserveSubmission> Submit(
        Claim claim,
        ReserveTransactionType type,
        Money amount,
        string? changeReason,
        Guid submittedByUserId,
        decimal approvedClaimTotal,
        ReserveAuthorityPolicy policy,
        DateTimeOffset now)
    {
        if (type == ReserveTransactionType.Reverse)
        {
            throw new ArgumentException("Use SubmitReversal for a reversal.", nameof(type));
        }

        var canSubmit = CheckCanSubmit(claim, changeReason);
        if (canSubmit.IsFailure)
        {
            return Result.Failure<ReserveSubmission>(canSubmit.Errors);
        }

        if (!string.Equals(amount.Currency, Currency, StringComparison.Ordinal))
        {
            return ReserveErrors.CurrencyMismatch(Currency);
        }

        if (type == ReserveTransactionType.Add && amount.Amount <= 0m && !MayGoNegative)
        {
            return ReserveErrors.AmountMustBePositive;
        }

        if (amount.Amount == 0m)
        {
            return ReserveErrors.AmountMustNotBeZero;
        }

        if (WouldGoNegative(amount.Amount))
        {
            return ReserveErrors.BalanceWouldBeNegative;
        }

        return AddTransaction(claim, type, amount, changeReason!, submittedByUserId, approvedClaimTotal, policy, now);
    }

    /// <summary>
    /// Submits a Reverse transaction that takes the balance back to zero. Its amount is minus the balance now; if the
    /// balance changes before it is approved, the approval fails (decisions.md B20).
    /// </summary>
    public Result<ReserveSubmission> SubmitReversal(
        Claim claim,
        string? changeReason,
        Guid submittedByUserId,
        decimal approvedClaimTotal,
        ReserveAuthorityPolicy policy,
        DateTimeOffset now)
    {
        var canSubmit = CheckCanSubmit(claim, changeReason);
        if (canSubmit.IsFailure)
        {
            return Result.Failure<ReserveSubmission>(canSubmit.Errors);
        }

        if (CurrentAmount == 0m)
        {
            return ReserveErrors.NothingToReverse;
        }

        return AddTransaction(
            claim, ReserveTransactionType.Reverse, CurrentBalance.Negate(), changeReason!, submittedByUserId, approvedClaimTotal, policy, now);
    }

    /// <summary>
    /// Approves a pending transaction (spec 6.4). The approver can't be the submitter (BR-R-03) and their role must cover
    /// the transaction (BR-R-02). The balance and the $10M cap are checked again now, because other transactions may
    /// have been approved since submission (ARCHITECTURE 11.1, item 8).
    /// </summary>
    /// <param name="claim">The claim this component belongs to.</param>
    /// <param name="transactionId">The transaction to approve.</param>
    /// <param name="approverUserId">The approver.</param>
    /// <param name="approverRole">The approver's role.</param>
    /// <param name="approvedClaimTotal">The claim's approved total now (see <see cref="Submit"/>).</param>
    /// <param name="policy">The authority limits.</param>
    /// <param name="now">The current time (UTC).</param>
    public Result<ReserveTransaction> Approve(
        Claim claim,
        Guid transactionId,
        Guid approverUserId,
        UserRole approverRole,
        decimal approvedClaimTotal,
        ReserveAuthorityPolicy policy,
        DateTimeOffset now)
    {
        EnsureOwnClaim(claim);
        ArgumentNullException.ThrowIfNull(policy);

        if (claim.IsLocked)
        {
            return ClaimErrors.Locked;
        }

        var found = FindPending(transactionId);
        if (found.IsFailure)
        {
            return found;
        }

        var transaction = found.Value;
        if (transaction.SubmittedByUserId == approverUserId)
        {
            return ReserveErrors.SelfApproval;
        }

        if (!ReserveAuthorityPolicy.Covers(approverRole, transaction.RequiredAuthority))
        {
            return ReserveErrors.InsufficientAuthority;
        }

        if (transaction.TransactionType == ReserveTransactionType.Reverse && CurrentAmount + transaction.Amount != 0m)
        {
            return ReserveErrors.BalanceChangedSinceReversal;
        }

        if (WouldGoNegative(transaction.Amount))
        {
            return ReserveErrors.BalanceWouldBeNegative;
        }

        if (!claim.ReserveLimitOverride && policy.WouldExceedClaimTotal(ComponentType, transaction.Amount, approvedClaimTotal))
        {
            return ReserveErrors.ClaimLimitOverrideRequired;
        }

        var previousBalance = CurrentAmount;
        transaction.Approve(approverUserId, previousBalance, now);
        CurrentAmount += transaction.Amount;
        claim.RecordReserveChange();
        RaiseDomainEvent(new ReserveTransactionApproved(
            ClaimId, Id, transaction.Id, transaction.IdempotencyKey, transaction.Amount, CurrentAmount, approverUserId, now));
        return transaction;
    }

    /// <summary>
    /// Rejects a pending transaction with a reason (spec 6.4, BR-R-04). It needs the same authority as approving, and the
    /// submitter retracts instead (decisions.md B19). Allowed on a locked claim, so pending items can be cleared (B21).
    /// </summary>
    public Result<ReserveTransaction> Reject(
        Claim claim, Guid transactionId, Guid rejectedByUserId, UserRole rejecterRole, string? reason, DateTimeOffset now)
    {
        EnsureOwnClaim(claim);

        var found = FindPending(transactionId);
        if (found.IsFailure)
        {
            return found;
        }

        var transaction = found.Value;
        if (transaction.SubmittedByUserId == rejectedByUserId)
        {
            return ReserveErrors.SelfRejection;
        }

        if (!ReserveAuthorityPolicy.Covers(rejecterRole, transaction.RequiredAuthority))
        {
            return ReserveErrors.InsufficientAuthority;
        }

        var trimmedReason = reason?.Trim();
        if (string.IsNullOrEmpty(trimmedReason) || trimmedReason.Length > ReserveTransaction.RejectionReasonMaxLength)
        {
            return ReserveErrors.RejectionReasonRequired;
        }

        transaction.Reject(rejectedByUserId, trimmedReason, now);
        claim.RecordReserveChange();
        RaiseDomainEvent(new ReserveTransactionRejected(
            ClaimId, Id, transaction.Id, transaction.Amount, rejectedByUserId, trimmedReason, now));
        return transaction;
    }

    /// <summary>
    /// The submitter retracts a pending transaction, which sets it to Cancelled (spec 6.4). A pending transaction can't
    /// be modified; to change the amount, retract it and submit a new one. Allowed on a locked claim (decisions.md B21).
    /// </summary>
    public Result<ReserveTransaction> Retract(Claim claim, Guid transactionId, Guid userId, DateTimeOffset now)
    {
        EnsureOwnClaim(claim);

        var found = FindPending(transactionId);
        if (found.IsFailure)
        {
            return found;
        }

        var transaction = found.Value;
        if (transaction.SubmittedByUserId != userId)
        {
            return ReserveErrors.OnlySubmitterCanRetract;
        }

        transaction.Cancel(now);
        claim.RecordReserveChange();
        RaiseDomainEvent(new ReserveTransactionRetracted(ClaimId, Id, transaction.Id, transaction.Amount, userId, now));
        return transaction;
    }

    /// <summary>
    /// Queues a failed GL posting again (spec 11.3: the retry button on a Failed posting). Only the posting state
    /// changes: the amount, the balance and the claim stay as they are, so the claim's SLA clock doesn't restart.
    /// Allowed on a locked claim, because the transaction was approved before the claim was locked.
    /// </summary>
    /// <param name="transactionId">The transaction whose posting failed.</param>
    /// <param name="requestedByUserId">The user who pressed retry.</param>
    /// <param name="now">The current time (UTC).</param>
    public Result<ReserveTransaction> RetryPosting(Guid transactionId, Guid requestedByUserId, DateTimeOffset now)
    {
        var transaction = _transactions.Find(t => t.Id == transactionId);
        if (transaction is null)
        {
            return ReserveErrors.TransactionNotFound;
        }

        if (transaction.PostingStatus != PostingStatus.Failed)
        {
            return ReserveErrors.PostingNotFailed;
        }

        transaction.QueuePostingAgain();
        RaiseDomainEvent(new ReserveTransactionPostingRetried(
            ClaimId, Id, transaction.Id, transaction.IdempotencyKey, requestedByUserId, now));
        return transaction;
    }

    /// <summary>
    /// Appends a pending transaction with the next change sequence. <see cref="Submit"/> and
    /// <see cref="SubmitReversal"/> wrap this with the amount, authority and balance rules.
    /// </summary>
    internal Result<ReserveTransaction> AppendTransaction(
        ReserveTransactionType type, Money amount, string changeReason, RequiredAuthority requiredAuthority, Guid submittedByUserId, DateTimeOffset now)
    {
        if (!string.Equals(amount.Currency, Currency, StringComparison.Ordinal))
        {
            return ReserveErrors.CurrencyMismatch(Currency);
        }

        var transaction = ReserveTransaction.Create(
            Id, ClaimId, TakeNextChangeSequence(), type, amount, changeReason, requiredAuthority, submittedByUserId, now);
        _transactions.Add(transaction);
        return transaction;
    }

    /// <summary>The checks every submission shares: the claim (BR-C-06, decisions.md B14), the component and the reason.</summary>
    private Result CheckCanSubmit(Claim claim, string? changeReason)
    {
        EnsureOwnClaim(claim);

        if (claim.IsLocked)
        {
            return ClaimErrors.Locked;
        }

        if (!claim.HasPolicy)
        {
            return ReserveErrors.PolicyRequired;
        }

        if (Status != ReserveComponentStatus.Active)
        {
            return ReserveErrors.ComponentNotActive;
        }

        var trimmed = changeReason?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > ReserveTransaction.ChangeReasonMaxLength)
        {
            return ReserveErrors.ChangeReasonRequired;
        }

        return Result.Success();
    }

    /// <summary>
    /// Adds the transaction with its required authority. A transaction that would take the claim above $10M without
    /// the override always waits for a Manager, even a small one, and returns the warning (decisions.md B18).
    /// </summary>
    private Result<ReserveSubmission> AddTransaction(
        Claim claim,
        ReserveTransactionType type,
        Money amount,
        string changeReason,
        Guid submittedByUserId,
        decimal approvedClaimTotal,
        ReserveAuthorityPolicy policy,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentOutOfRangeException.ThrowIfNegative(approvedClaimTotal);

        var exceedsClaimLimit = !claim.ReserveLimitOverride
            && policy.WouldExceedClaimTotal(ComponentType, amount.Amount, approvedClaimTotal);
        var requiredAuthority = exceedsClaimLimit ? RequiredAuthority.Manager : policy.RequiredAuthorityFor(amount.Amount);

        var appended = AppendTransaction(type, amount, changeReason, requiredAuthority, submittedByUserId, now);
        if (appended.IsFailure)
        {
            return Result.Failure<ReserveSubmission>(appended.Errors);
        }

        var transaction = appended.Value;
        claim.RecordReserveChange();
        RaiseDomainEvent(new ReserveTransactionSubmitted(
            ClaimId,
            Id,
            transaction.Id,
            ComponentType,
            type,
            transaction.Amount,
            Currency,
            requiredAuthority,
            submittedByUserId,
            exceedsClaimLimit,
            now));

        if (requiredAuthority == RequiredAuthority.None)
        {
            transaction.AutoApprove(CurrentAmount, now);
            CurrentAmount += transaction.Amount;
            RaiseDomainEvent(new ReserveTransactionAutoApproved(
                ClaimId, Id, transaction.Id, transaction.IdempotencyKey, transaction.Amount, CurrentAmount, now));
        }

        return new ReserveSubmission(transaction, exceedsClaimLimit);
    }

    /// <summary>Decision B5: only SubrogationRecoverable may go below zero.</summary>
    private bool WouldGoNegative(decimal amount) => !MayGoNegative && CurrentAmount + amount < 0m;

    private Result<ReserveTransaction> FindPending(Guid transactionId)
    {
        var transaction = _transactions.Find(t => t.Id == transactionId);
        if (transaction is null)
        {
            return ReserveErrors.TransactionNotFound;
        }

        return transaction.IsPending ? transaction : ReserveErrors.TransactionNotPending;
    }

    private void EnsureOwnClaim(Claim claim)
    {
        ArgumentNullException.ThrowIfNull(claim);
        if (claim.Id != ClaimId)
        {
            throw new ArgumentException("The claim is not the one this reserve belongs to.", nameof(claim));
        }
    }
}
