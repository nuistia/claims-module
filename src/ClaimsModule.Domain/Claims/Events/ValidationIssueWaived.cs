using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims.Events;

public sealed record ValidationIssueWaived(
    Guid ClaimId, Guid IssueId, string Code, Guid UserId, string Reason, DateTimeOffset OccurredAt) : IDomainEvent;
