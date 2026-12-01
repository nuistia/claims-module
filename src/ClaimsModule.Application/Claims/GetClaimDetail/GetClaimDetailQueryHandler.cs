using AutoMapper;
using AutoMapper.QueryableExtensions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Claims.GetClaimDetail;

internal sealed class GetClaimDetailQueryHandler : IQueryHandler<GetClaimDetailQuery, ClaimDetailDto>
{
    /// <summary>How many audit entries the detail carries; the Audit Log tab pages through the rest.</summary>
    public const int RecentAuditEntryCount = 10;

    private readonly IReadDbContext _readDb;
    private readonly IMapper _mapper;
    private readonly TimeProvider _timeProvider;

    public GetClaimDetailQueryHandler(IReadDbContext readDb, IMapper mapper, TimeProvider timeProvider)
    {
        _readDb = readDb;
        _mapper = mapper;
        _timeProvider = timeProvider;
    }

    public async Task<Result<ClaimDetailDto>> Handle(GetClaimDetailQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var claim = await _readDb.Claims
            .Where(c => c.Id == request.ClaimId)
            .ProjectTo<ClaimDetailDto>(_mapper.ConfigurationProvider)
            .FirstOrDefaultAsync(cancellationToken);

        if (claim is null)
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        var reserves = await _readDb.ReserveComponents
            .Where(r => r.ClaimId == claim.Id)
            .ProjectTo<ReserveComponentSummaryDto>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        // Sorted here: the column holds the enum name, so SQL would sort alphabetically, not in spec order.
        claim.Reserves = [.. reserves.OrderBy(r => r.ComponentType)];

        claim.TotalReserves = await ClaimReadModel.TotalReserves(_readDb, [claim.Id])
            .Select(t => t.Amount)
            .FirstOrDefaultAsync(cancellationToken);

        claim.Documents = await _readDb.ClaimDocuments
            .Where(d => d.ClaimId == claim.Id)
            .OrderByDescending(d => d.UploadedAt)
            .ProjectTo<ClaimDocumentDto>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        claim.RecentAuditEntries = await _readDb.ClaimAuditLog
            .Where(a => a.ClaimId == claim.Id)
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Take(RecentAuditEntryCount)
            .ProjectTo<AuditEntryDto>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);
        await AuditReadModel.FillUserNamesAsync(_readDb, claim.RecentAuditEntries, cancellationToken);

        claim.LossEvent.CauseOfLossName = await _readDb.CauseOfLossCodes
            .Where(c => c.Code == claim.LossEvent.CauseOfLossCode)
            .Select(c => c.Name)
            .FirstOrDefaultAsync(cancellationToken);

        if (claim.AssignedHandlerId is { } handlerId)
        {
            claim.AssignedHandlerName = await _readDb.AppUsers
                .Where(u => u.Id == handlerId)
                .Select(u => u.DisplayName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        claim.IsSlaBreached = ClaimSla.IsBreached(claim.Status, claim.LastUpdatedAt, _timeProvider.GetUtcNow());

        return claim;
    }
}
