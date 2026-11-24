using ClaimsModule.Domain.Documents;

namespace ClaimsModule.Application.Abstractions.Persistence;

/// <summary>Loads and adds ClaimDocument aggregates for commands.</summary>
public interface IClaimDocumentRepository
{
    Task<ClaimDocument?> GetByIdAsync(Guid documentId, CancellationToken cancellationToken = default);

    void Add(ClaimDocument document);
}
