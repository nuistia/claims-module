using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Reserves.Events;

/// <summary>The submitter retracted a pending transaction; it is now Cancelled (audit <c>RESERVE_RETRACTED</c>).</summary>
public sealed record ReserveTransactionRetracted(
    Guid ClaimId, Guid ReserveComponentId, Guid TransactionId, decimal Amount, Guid RetractedByUserId, DateTimeOffset OccurredAt) : IDomainEvent;
