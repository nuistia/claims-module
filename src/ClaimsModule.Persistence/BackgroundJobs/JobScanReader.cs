using ClaimsModule.Application.Abstractions.BackgroundJobs;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence.BackgroundJobs;

/// <summary>
/// The recurring jobs' scans across every organisation (decisions.md B23). <c>IgnoreQueryFilters</c> drops the tenant
/// filter, and with it the soft-delete filter, so every query here checks <c>IsDeleted</c> itself.
/// </summary>
internal sealed class JobScanReader : IJobScanReader
{
    private readonly ClaimsDbContext _dbContext;

    public JobScanReader(ClaimsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<GlPostingJobRequest>> ListUnpostedTransactionsAsync(
        DateTimeOffset approvedBefore, CancellationToken cancellationToken = default) =>
        await _dbContext.ReserveTransactions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => !EF.Property<bool>(t, ShadowProperties.IsDeleted)
                && t.PostingStatus == PostingStatus.Pending
                && (t.ApprovalStatus == ApprovalStatus.AutoApproved || t.ApprovalStatus == ApprovalStatus.Approved)
                && t.ApprovedAt < approvedBefore)
            .Select(t => new GlPostingJobRequest(
                t.Id, t.ClaimId, t.IdempotencyKey, EF.Property<Guid>(t, ShadowProperties.OrganizationEntityId), null))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SlaBreachCandidate>> ListSlaBreachCandidatesAsync(
        DateTimeOffset notUpdatedSince, DateTimeOffset noBreachEntrySince, CancellationToken cancellationToken = default) =>
        await _dbContext.Claims
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => !EF.Property<bool>(c, ShadowProperties.IsDeleted)
                && (c.Status == ClaimStatus.Draft || c.Status == ClaimStatus.Open)
                && EF.Property<DateTimeOffset>(c, ShadowProperties.UpdatedAt) < notUpdatedSince
                && !_dbContext.ClaimAuditLog.IgnoreQueryFilters().Any(e =>
                    e.ClaimId == c.Id
                    && e.EventType == AuditEventTypes.SlaBreachDetected
                    && e.CreatedAt >= noBreachEntrySince))
            .Select(c => new SlaBreachCandidate(EF.Property<Guid>(c, ShadowProperties.OrganizationEntityId), c.Id))
            .ToListAsync(cancellationToken);
}
