using AutoMapper;
using AutoMapper.QueryableExtensions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Claims.GetClaimDetail;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Reserves;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Reserves.GetClaimReserves;

internal sealed class GetClaimReservesQueryHandler : IQueryHandler<GetClaimReservesQuery, ClaimReservesDto>
{
    private readonly IReadDbContext _readDb;
    private readonly IMapper _mapper;

    public GetClaimReservesQueryHandler(IReadDbContext readDb, IMapper mapper)
    {
        _readDb = readDb;
        _mapper = mapper;
    }

    public async Task<Result<ClaimReservesDto>> Handle(GetClaimReservesQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var claim = await _readDb.Claims
            .Where(c => c.Id == request.ClaimId)
            .Select(c => new { c.ReserveLimitOverride })
            .FirstOrDefaultAsync(cancellationToken);
        if (claim is null)
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        var componentsOfClaim = _readDb.ReserveComponents.Where(r => r.ClaimId == request.ClaimId);

        // Enum columns hold names, so the components are sorted in memory, in the enum's order.
        var components = await componentsOfClaim
            .ProjectTo<ReserveComponentSummaryDto>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        // Ids are sequential, so they break ties between transactions submitted at the same moment.
        var transactions = await componentsOfClaim
            .SelectMany(r => r.Transactions)
            .OrderByDescending(t => t.SubmittedAt)
            .ThenByDescending(t => t.Id)
            .ProjectTo<ReserveTransactionDto>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        var componentTypes = components.ToDictionary(c => c.Id, c => c.ComponentType);
        foreach (var transaction in transactions)
        {
            transaction.ComponentType = componentTypes[transaction.ReserveComponentId];
        }

        await ReserveReadModel.FillUserNamesAsync(_readDb, transactions, cancellationToken);

        return new ClaimReservesDto
        {
            TotalReserves = components
                .Where(c => ReserveAuthorityPolicy.CountsTowardsClaimTotal(c.ComponentType))
                .Sum(c => c.CurrentAmount),
            ReserveLimitOverride = claim.ReserveLimitOverride,
            Components = [.. components.OrderBy(c => c.ComponentType)],
            Transactions = transactions,
        };
    }
}
