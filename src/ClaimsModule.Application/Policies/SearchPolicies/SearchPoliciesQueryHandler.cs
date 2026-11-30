using AutoMapper;
using AutoMapper.QueryableExtensions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Common;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Common.Results;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Policies.SearchPolicies;

internal sealed class SearchPoliciesQueryHandler : IQueryHandler<SearchPoliciesQuery, IReadOnlyList<PolicyDto>>
{
    /// <summary>An autocomplete needs a short list, not every match.</summary>
    public const int MaxResults = 20;

    private readonly IReadDbContext _readDb;
    private readonly IMapper _mapper;

    public SearchPoliciesQueryHandler(IReadDbContext readDb, IMapper mapper)
    {
        _readDb = readDb;
        _mapper = mapper;
    }

    public async Task<Result<IReadOnlyList<PolicyDto>>> Handle(SearchPoliciesQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var policies = _readDb.Policies;
        if (!string.IsNullOrWhiteSpace(request.Q))
        {
            var pattern = $"%{LikePattern.Escape(request.Q.Trim())}%";
            policies = policies.Where(p =>
                EF.Functions.Like(p.PolicyNumber, pattern, LikePattern.EscapeCharacter)
                || EF.Functions.Like(p.ClientName, pattern, LikePattern.EscapeCharacter));
        }

        return await policies
            .OrderBy(p => p.PolicyNumber)
            .Take(MaxResults)
            .ProjectTo<PolicyDto>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);
    }
}
