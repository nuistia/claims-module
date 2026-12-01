using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.Repositories;

internal sealed class ReserveComponentRepository : IReserveComponentRepository
{
    private readonly ClaimsDbContext _dbContext;
    private readonly ICurrentUser _currentUser;

    public ReserveComponentRepository(ClaimsDbContext dbContext, ICurrentUser currentUser)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<ReserveComponent>> ListByClaimAsync(Guid claimId, CancellationToken cancellationToken = default) =>
        await _dbContext.ReserveComponents
            .Include(r => r.Transactions)
            .Where(r => r.ClaimId == claimId)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

    public void Add(ReserveComponent component) => _dbContext.ReserveComponents.Add(component);

    public Task<bool> TryMarkPostedAsync(
        Guid transactionId, string idempotencyKey, string? jobId, DateTimeOffset postedAt, CancellationToken cancellationToken = default) =>
        TryMovePendingPostingAsync(transactionId, idempotencyKey, PostingStatus.Posted, jobId, postedAt, cancellationToken);

    public Task<bool> TryMarkPostingFailedAsync(
        Guid transactionId, string idempotencyKey, string? jobId, DateTimeOffset failedAt, CancellationToken cancellationToken = default) =>
        TryMovePendingPostingAsync(transactionId, idempotencyKey, PostingStatus.Failed, jobId, failedAt, cancellationToken);

    /// <summary>
    /// One <c>UPDATE … WHERE PostingStatus = 'Pending'</c> (decisions.md A6). <c>ExecuteUpdate</c> bypasses the save
    /// interceptor, so the modified columns are set here; the tenant and soft-delete filters still apply.
    /// </summary>
    private async Task<bool> TryMovePendingPostingAsync(
        Guid transactionId,
        string idempotencyKey,
        PostingStatus newStatus,
        string? jobId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId;
        DateTimeOffset? postedAt = newStatus == PostingStatus.Posted ? now : null;

        int updated = await _dbContext.ReserveTransactions
            .Where(t => t.Id == transactionId && t.IdempotencyKey == idempotencyKey && t.PostingStatus == PostingStatus.Pending)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(t => t.PostingStatus, newStatus)
                    .SetProperty(t => t.PostingJobId, jobId)
                    .SetProperty(t => t.PostedAt, postedAt)
                    .SetProperty(t => EF.Property<DateTimeOffset?>(t, ShadowProperties.UpdatedAt), now)
                    .SetProperty(t => EF.Property<Guid?>(t, ShadowProperties.UserModified), userId),
                cancellationToken);

        return updated == 1;
    }
}
