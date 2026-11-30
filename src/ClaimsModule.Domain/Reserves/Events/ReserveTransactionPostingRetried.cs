using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Reserves.Events;

/// <summary>
/// A failed GL posting was queued again (audit <c>GL_POSTING_RETRY_REQUESTED</c>); the posting job is enqueued after
/// commit with the same idempotency key.
/// </summary>
public sealed record ReserveTransactionPostingRetried(
    Guid ClaimId,
    Guid ReserveComponentId,
    Guid TransactionId,
    string IdempotencyKey,
    Guid RequestedByUserId,
    DateTimeOffset OccurredAt) : IDomainEvent;
