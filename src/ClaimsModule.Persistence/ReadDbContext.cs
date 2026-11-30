using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Persistence;

/// <summary>
/// No-tracking views over the same scoped <see cref="ClaimsDbContext"/>, so queries see the request's tenant and
/// soft-delete filters but never put entities in the change tracker.
/// </summary>
internal sealed class ReadDbContext : IReadDbContext
{
    private readonly ClaimsDbContext _dbContext;

    public ReadDbContext(ClaimsDbContext dbContext) => _dbContext = dbContext;

    public IQueryable<Claim> Claims => _dbContext.Claims.AsNoTracking();

    public IQueryable<ReserveComponent> ReserveComponents => _dbContext.ReserveComponents.AsNoTracking();

    public IQueryable<ClaimDocument> ClaimDocuments => _dbContext.ClaimDocuments.AsNoTracking();

    public IQueryable<ClaimAuditLogEntry> ClaimAuditLog => _dbContext.ClaimAuditLog.AsNoTracking();

    public IQueryable<Policy> Policies => _dbContext.Policies.AsNoTracking();

    public IQueryable<CauseOfLossCode> CauseOfLossCodes => _dbContext.CauseOfLossCodes.AsNoTracking();

    public IQueryable<ClaimStatusTransition> ClaimStatusTransitions => _dbContext.ClaimStatusTransitions.AsNoTracking();

    public IQueryable<AppUser> AppUsers => _dbContext.AppUsers.AsNoTracking();
}
