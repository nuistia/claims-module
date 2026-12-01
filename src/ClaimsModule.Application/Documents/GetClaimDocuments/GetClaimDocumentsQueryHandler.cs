using AutoMapper;
using AutoMapper.QueryableExtensions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Documents.GetClaimDocuments;

internal sealed class GetClaimDocumentsQueryHandler : IQueryHandler<GetClaimDocumentsQuery, IReadOnlyList<DocumentDto>>
{
    private readonly IReadDbContext _readDb;
    private readonly IMapper _mapper;
    private readonly DocumentLinks _links;

    public GetClaimDocumentsQueryHandler(IReadDbContext readDb, IMapper mapper, DocumentLinks links)
    {
        _readDb = readDb;
        _mapper = mapper;
        _links = links;
    }

    public async Task<Result<IReadOnlyList<DocumentDto>>> Handle(GetClaimDocumentsQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!await _readDb.Claims.AnyAsync(c => c.Id == request.ClaimId, cancellationToken))
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        // Ids are sequential, so they break ties between files uploaded at the same moment.
        var documents = await _readDb.ClaimDocuments
            .Where(d => d.ClaimId == request.ClaimId)
            .OrderByDescending(d => d.UploadedAt)
            .ThenByDescending(d => d.Id)
            .ProjectTo<DocumentDto>(_mapper.ConfigurationProvider)
            .ToListAsync(cancellationToken);

        await _links.FillAsync(documents, cancellationToken);
        return documents;
    }
}
