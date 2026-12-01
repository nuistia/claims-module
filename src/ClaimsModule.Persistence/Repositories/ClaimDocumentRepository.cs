using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Domain.Documents;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.Repositories;

internal sealed class ClaimDocumentRepository : IClaimDocumentRepository
{
    private readonly ClaimsDbContext _dbContext;

    public ClaimDocumentRepository(ClaimsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<ClaimDocument?> GetByIdAsync(Guid documentId, CancellationToken cancellationToken = default) =>
        _dbContext.ClaimDocuments.FirstOrDefaultAsync(d => d.Id == documentId, cancellationToken);

    public void Add(ClaimDocument document) => _dbContext.ClaimDocuments.Add(document);
}
