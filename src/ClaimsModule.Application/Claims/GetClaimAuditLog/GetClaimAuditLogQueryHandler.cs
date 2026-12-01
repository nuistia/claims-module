using AutoMapper;
using AutoMapper.QueryableExtensions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Claims.GetClaimDetail;
using ClaimsModule.Application.Common;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Claims.GetClaimAuditLog;

internal sealed class GetClaimAuditLogQueryHandler : IQueryHandler<GetClaimAuditLogQuery, PagedResult<AuditEntryDto>>
{
    private readonly IReadDbContext _readDb;
    private readonly IMapper _mapper;

    public GetClaimAuditLogQueryHandler(IReadDbContext readDb, IMapper mapper)
    {
        _readDb = readDb;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<AuditEntryDto>>> Handle(GetClaimAuditLogQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // The claim goes through the tenant filter, so another organisation's claim id gives 404, not an empty log.
        if (!await _readDb.Claims.AnyAsync(c => c.Id == request.ClaimId, cancellationToken))
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        var entries = _readDb.ClaimAuditLog.Where(a => a.ClaimId == request.ClaimId);
        var totalCount = await entries.CountAsync(cancellationToken);

        // Same order as the detail's recent entries: newest first, the sequential id breaking ties.
        var items = await entries
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ProjectTo<AuditEntryDto>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);
        await AuditReadModel.FillUserNamesAsync(_readDb, items, cancellationToken);

        return new PagedResult<AuditEntryDto>(items, request.Page, request.PageSize, totalCount);
    }
}
