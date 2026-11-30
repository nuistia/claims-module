using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims.Events;

/// <summary>A Manager allowed this claim's reserves to total more than $10M (BR-R-05; audit <c>RESERVE_LIMIT_OVERRIDE_SET</c>).</summary>
public sealed record ReserveLimitOverrideSet(Guid ClaimId, Guid SetByUserId, DateTimeOffset OccurredAt) : IDomainEvent;
