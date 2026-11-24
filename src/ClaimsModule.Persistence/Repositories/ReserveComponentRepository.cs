using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Domain.Reserves;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.Repositories;

internal sealed class ReserveComponentRepository : IReserveComponentRepository
{
    private readonly ClaimsDbContext _dbContext;

    public ReserveComponentRepository(ClaimsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<ReserveComponent>> ListByClaimAsync(Guid claimId, CancellationToken cancellationToken = default) =>
        await _dbContext.ReserveComponents
            .Include(r => r.Transactions)
            .Where(r => r.ClaimId == claimId)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

    public void Add(ReserveComponent component) => _dbContext.ReserveComponents.Add(component);
}
