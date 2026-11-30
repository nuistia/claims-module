using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common.Results;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.ReferenceData.GetClaimStatuses;

internal sealed class GetClaimStatusesQueryHandler : IQueryHandler<GetClaimStatusesQuery, IReadOnlyList<ClaimStatusDto>>
{
    private readonly IReadDbContext _readDb;

    public GetClaimStatusesQueryHandler(IReadDbContext readDb) => _readDb = readDb;

    public async Task<Result<IReadOnlyList<ClaimStatusDto>>> Handle(
        GetClaimStatusesQuery request, CancellationToken cancellationToken)
    {
        var transitions = await _readDb.ClaimStatusTransitions
            .Select(t => new { t.FromStatus, t.ToStatus, t.RequiredRole })
            .ToListAsync(cancellationToken);

        // Every status is listed, in the enum's lifecycle order, even one with no way out.
        return Enum.GetValues<ClaimStatus>()
            .Select(status => new ClaimStatusDto(
                status,
                transitions
                    .Where(t => t.FromStatus == status)
                    .OrderBy(t => t.ToStatus)
                    .Select(t => new ClaimStatusTransitionDto(t.ToStatus, t.RequiredRole))
                    .ToList()))
            .ToList();
    }
}
