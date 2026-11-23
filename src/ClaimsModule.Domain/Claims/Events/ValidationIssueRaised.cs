using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims.Events;

public sealed record ValidationIssueRaised(
    Guid ClaimId, Guid IssueId, string Code, ValidationSeverity Severity, DateTimeOffset OccurredAt) : IDomainEvent;
