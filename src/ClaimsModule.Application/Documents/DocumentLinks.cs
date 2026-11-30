using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Abstractions.Storage;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Documents;

/// <summary>Fills in what a <see cref="DocumentDto"/> needs beyond its row: the uploader's name and a download link.</summary>
internal sealed class DocumentLinks
{
    private readonly IReadDbContext _readDb;
    private readonly IStorageService _storage;

    public DocumentLinks(IReadDbContext readDb, IStorageService storage)
    {
        _readDb = readDb;
        _storage = storage;
    }

    public async Task FillAsync(IReadOnlyCollection<DocumentDto> documents, CancellationToken cancellationToken)
    {
        if (documents.Count == 0)
        {
            return;
        }

        var uploaderIds = documents.Select(d => d.UploadedByUserId).Distinct().ToList();
        var names = await _readDb.AppUsers
            .Where(u => uploaderIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken);

        foreach (var document in documents)
        {
            document.UploadedByName = names.GetValueOrDefault(document.UploadedByUserId);

            var link = await GetLinkAsync(document.BlobPath, document.DocumentName, document.ContentType, cancellationToken);
            document.DownloadUrl = link.Url;
            document.DownloadUrlExpiresAt = link.ExpiresAt;
        }
    }

    public Task<DownloadLink> GetLinkAsync(
        string blobPath, string documentName, string contentType, CancellationToken cancellationToken) =>
        _storage.GetDownloadLinkAsync(blobPath, documentName, contentType, DocumentRules.DownloadLinkLifetime, cancellationToken);
}
