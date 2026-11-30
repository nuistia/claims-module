using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Reserves.Events;

/// <summary>A pending transaction was approved (audit <c>RESERVE_APPROVED</c>); GL posting is enqueued after commit.</summary>
public sealed record ReserveTransactionApproved(
    Guid ClaimId,
    Guid ReserveComponentId,
    Guid TransactionId,
    decimal Amount,
    decimal NewBalance,
    Guid ApprovedByUserId,
    DateTimeOffset OccurredAt) : IDomainEvent;
