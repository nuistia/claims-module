using AutoMapper;
using AutoMapper.QueryableExtensions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Common.Results;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.ReferenceData.GetCauseOfLossCodes;

internal sealed class GetCauseOfLossCodesQueryHandler : IQueryHandler<GetCauseOfLossCodesQuery, IReadOnlyList<CauseOfLossCodeDto>>
{
    private readonly IReadDbContext _readDb;
    private readonly IMapper _mapper;

    public GetCauseOfLossCodesQueryHandler(IReadDbContext readDb, IMapper mapper)
    {
        _readDb = readDb;
        _mapper = mapper;
    }

    public async Task<Result<IReadOnlyList<CauseOfLossCodeDto>>> Handle(
        GetCauseOfLossCodesQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var codes = _readDb.CauseOfLossCodes.Where(c => c.IsActive);
        if (request.PerilCategory is { } category)
        {
            codes = codes.Where(c => c.PerilCategory == category);
        }

        return await codes
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Code)
            .ProjectTo<CauseOfLossCodeDto>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);
    }
}
