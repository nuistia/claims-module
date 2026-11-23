using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Reserves.Enums;

namespace ClaimsModule.Domain.Reserves;

/// <summary>
/// A reserve component of a claim, for example its Indemnity reserve (spec 9.5). Aggregate root of its
/// transactions; one component per type per claim.
/// </summary>
/// <remarks>
/// <see cref="CurrentAmount"/> is a cached sum of the approved transactions, kept in step by this aggregate.
/// Submitting, approving, rejecting and retracting transactions (with the authority, self-approval and
/// balance rules) are added with the backend commands.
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
    /// Appends a pending transaction with the next change sequence. The backend's submit command wraps this with
    /// the amount, authority and balance rules.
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
}
