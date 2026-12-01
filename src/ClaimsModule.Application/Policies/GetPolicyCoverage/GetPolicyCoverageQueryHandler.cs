using AutoMapper;
using AutoMapper.QueryableExtensions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Common.Results;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Policies.GetPolicyCoverage;

internal sealed class GetPolicyCoverageQueryHandler : IQueryHandler<GetPolicyCoverageQuery, PolicyDto>
{
    private readonly IReadDbContext _readDb;
    private readonly IMapper _mapper;

    public GetPolicyCoverageQueryHandler(IReadDbContext readDb, IMapper mapper)
    {
        _readDb = readDb;
        _mapper = mapper;
    }

    public async Task<Result<PolicyDto>> Handle(GetPolicyCoverageQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var policy = await _readDb.Policies
            .Where(p => p.Id == request.PolicyId)
            .ProjectTo<PolicyDto>(_mapper.ConfigurationProvider)
            .FirstOrDefaultAsync(cancellationToken);

        return policy is null ? PolicyErrors.NotFound(request.PolicyId) : policy;
    }
}
