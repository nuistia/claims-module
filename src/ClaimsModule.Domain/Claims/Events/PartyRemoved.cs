using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims.Events;

public sealed record PartyRemoved(Guid ClaimId, Guid PartyId, PartyRole PartyRole, DateTimeOffset OccurredAt) : IDomainEvent;
