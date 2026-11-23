using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Documents.Events;

public sealed record DocumentUploaded(Guid ClaimId, Guid DocumentId, string DocumentName, DateTimeOffset OccurredAt) : IDomainEvent;
