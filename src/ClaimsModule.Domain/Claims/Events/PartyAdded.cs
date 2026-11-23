using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims.Events;

public sealed record PartyAdded(Guid ClaimId, Guid PartyId, PartyRole PartyRole, DateTimeOffset OccurredAt) : IDomainEvent;
