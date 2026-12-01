using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Reserves.Events;

/// <summary>
/// A pending transaction was approved (audit <c>RESERVE_APPROVED</c>); GL posting is enqueued after commit with its
/// idempotency key <c>Reserve:{ReserveId}:Change:{ChangeSequence}</c> (BR-R-06).
/// </summary>
public sealed record ReserveTransactionApproved(
    Guid ClaimId,
    Guid ReserveComponentId,
    Guid TransactionId,
    string IdempotencyKey,
    decimal Amount,
    decimal NewBalance,
    Guid ApprovedByUserId,
    DateTimeOffset OccurredAt) : IDomainEvent;
