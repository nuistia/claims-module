namespace ClaimsModule.Application.Abstractions.Storage;

/// <summary>
/// Where document bytes live (spec 13, BR-D-03): Azure Blob Storage in Azure, the local file system in development.
/// Infrastructure picks the implementation from the <c>StorageProvider</c> setting. Paths are relative to the
/// <c>claim-documents</c> container (or the local root folder), for example <c>{orgId}/{claimId}/{documentId}-{name}</c>.
/// </summary>
public interface IStorageService
{
    /// <summary>Stores a new file. Never overwrites: a path that already exists is an error.</summary>
    Task UploadAsync(string path, Stream content, string contentType, CancellationToken cancellationToken = default);

    /// <summary>Removes a file if it exists. Used to clean up when the document row can't be saved (decisions.md T7).</summary>
    Task DeleteAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>
    /// A read-only link the browser opens directly, valid for <paramref name="lifetime"/>, so the bytes never pass
    /// through the API (BR-D-02).
    /// </summary>
    /// <param name="path">The file's path.</param>
    /// <param name="fileName">The name the browser shows or saves the file as.</param>
    /// <param name="contentType">The MIME type the browser receives.</param>
    /// <param name="lifetime">How long the link works.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    Task<DownloadLink> GetDownloadLinkAsync(
        string path, string fileName, string contentType, TimeSpan lifetime, CancellationToken cancellationToken = default);
}
