using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Reserves.Events;

/// <summary>
/// A transaction within the auto-approval limit was approved on submission (audit <c>RESERVE_AUTO_APPROVED</c>);
/// GL posting is enqueued after commit with its idempotency key <c>Reserve:{ReserveId}:Change:{ChangeSequence}</c> (BR-R-06).
/// </summary>
public sealed record ReserveTransactionAutoApproved(
    Guid ClaimId,
    Guid ReserveComponentId,
    Guid TransactionId,
    string IdempotencyKey,
    decimal Amount,
    decimal NewBalance,
    DateTimeOffset OccurredAt) : IDomainEvent;
