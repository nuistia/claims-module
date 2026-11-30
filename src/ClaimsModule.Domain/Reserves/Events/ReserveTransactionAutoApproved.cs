using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Reserves.Events;

/// <summary>
/// A transaction within the auto-approval limit was approved on submission (audit <c>RESERVE_AUTO_APPROVED</c>);
/// GL posting is enqueued after commit.
/// </summary>
public sealed record ReserveTransactionAutoApproved(
    Guid ClaimId, Guid ReserveComponentId, Guid TransactionId, decimal Amount, decimal NewBalance, DateTimeOffset OccurredAt) : IDomainEvent;
