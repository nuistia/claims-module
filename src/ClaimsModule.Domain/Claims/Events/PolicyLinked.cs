using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims.Events;

public sealed record PolicyLinked(Guid ClaimId, Guid PolicyId, string PolicyNumber, DateTimeOffset OccurredAt) : IDomainEvent;
