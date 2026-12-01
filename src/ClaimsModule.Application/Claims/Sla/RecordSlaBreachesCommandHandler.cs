using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Audit;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common.Results;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Claims.Sla;

/// <summary>
/// Checks each candidate again inside the organisation (status, last update, last breach entry), so the command is
/// correct on its own and a repeated run writes nothing new. Entries go through the audit log service only.
/// </summary>
internal sealed class RecordSlaBreachesCommandHandler : ICommandHandler<RecordSlaBreachesCommand, int>
{
    /// <summary>The spec's description (spec 12.2).</summary>
    internal const string BreachDescription = "Claim has not been updated in 48 hours";

    private readonly IReadDbContext _readDb;
    private readonly IAuditLogService _auditLog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public RecordSlaBreachesCommandHandler(
        IReadDbContext readDb, IAuditLogService auditLog, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    {
        _readDb = readDb;
        _auditLog = auditLog;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<int>> Handle(RecordSlaBreachesCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.ClaimIds.Count == 0)
        {
            return 0;
        }

        var now = _timeProvider.GetUtcNow();
        var notUpdatedSince = now - ClaimSla.BreachAfter;
        var noEntrySince = now - ClaimSla.BreachEntryInterval;
        var claimIds = request.ClaimIds.Distinct().ToList();

        var breached = await _readDb.Claims
            .Where(c => claimIds.Contains(c.Id)
                && (c.Status == ClaimStatus.Draft || c.Status == ClaimStatus.Open)
                && EF.Property<DateTimeOffset>(c, AuditColumns.UpdatedAt) < notUpdatedSince)
            .Select(c => new { c.Id, c.Status, LastUpdatedAt = EF.Property<DateTimeOffset>(c, AuditColumns.UpdatedAt) })
            .ToListAsync(cancellationToken);

        var recentlyReported = await _readDb.ClaimAuditLog
            .Where(e => claimIds.Contains(e.ClaimId)
                && e.EventType == AuditEventTypes.SlaBreachDetected
                && e.CreatedAt >= noEntrySince)
            .Select(e => e.ClaimId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var toReport = breached.Where(c => !recentlyReported.Contains(c.Id)).ToList();
        foreach (var claim in toReport)
        {
            _auditLog.Add(new AuditEntry(claim.Id, AuditEventTypes.SlaBreachDetected, BreachDescription, now)
            {
                NewValue = AuditJson.Serialize(new { Status = claim.Status.ToString(), claim.LastUpdatedAt }),
            });
        }

        if (toReport.Count > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return toReport.Count;
    }
}
