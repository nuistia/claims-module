using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Documents;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Documents.GetDocumentDownloadUrl;

internal sealed class GetDocumentDownloadUrlQueryHandler : IQueryHandler<GetDocumentDownloadUrlQuery, DocumentDownloadLinkDto>
{
    private readonly IReadDbContext _readDb;
    private readonly DocumentLinks _links;

    public GetDocumentDownloadUrlQueryHandler(IReadDbContext readDb, DocumentLinks links)
    {
        _readDb = readDb;
        _links = links;
    }

    public async Task<Result<DocumentDownloadLinkDto>> Handle(GetDocumentDownloadUrlQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!await _readDb.Claims.AnyAsync(c => c.Id == request.ClaimId, cancellationToken))
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        var document = await _readDb.ClaimDocuments
            .Where(d => d.Id == request.DocumentId && d.ClaimId == request.ClaimId)
            .Select(d => new { d.BlobPath, d.DocumentName, d.ContentType })
            .FirstOrDefaultAsync(cancellationToken);
        if (document is null)
        {
            return DocumentErrors.NotFound(request.DocumentId);
        }

        var link = await _links.GetLinkAsync(document.BlobPath, document.DocumentName, document.ContentType, cancellationToken);
        return new DocumentDownloadLinkDto(link.Url, link.ExpiresAt);
    }
}
