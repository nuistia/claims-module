using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Claims.Events;

public sealed record ClaimNotesUpdated(Guid ClaimId, string? OldNotes, string? NewNotes, DateTimeOffset OccurredAt) : IDomainEvent;
