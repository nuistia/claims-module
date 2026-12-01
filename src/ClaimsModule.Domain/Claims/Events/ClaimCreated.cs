using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims.Events;

public sealed record ClaimCreated(Guid ClaimId, ClaimNumber ClaimNumber, DateTimeOffset OccurredAt) : IDomainEvent;
