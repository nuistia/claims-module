using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Reserves.Events;

/// <summary>A pending transaction was rejected with a reason (audit <c>RESERVE_REJECTED</c>).</summary>
public sealed record ReserveTransactionRejected(
    Guid ClaimId,
    Guid ReserveComponentId,
    Guid TransactionId,
    decimal Amount,
    Guid RejectedByUserId,
    string Reason,
    DateTimeOffset OccurredAt) : IDomainEvent;
