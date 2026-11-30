using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims.Events;

public sealed record ValidationIssueAcknowledged(
    Guid ClaimId, Guid IssueId, string Code, Guid UserId, DateTimeOffset OccurredAt) : IDomainEvent;
