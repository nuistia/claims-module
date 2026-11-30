using System.Net.Mime;
using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using ClaimsModule.Application.Abstractions.Storage;
using Microsoft.Extensions.Options;

namespace ClaimsModule.Infrastructure.Storage;

/// <summary>
/// Claim documents in Azure Blob Storage (spec 13; BR-D-01, BR-D-02). The API signs in with its managed identity, and
/// download links are read-only <b>user-delegation</b> SAS URLs, signed with a key Azure issues to that identity, so
/// no account key exists anywhere (decisions.md Z11).
/// </summary>
/// <remarks>
/// A user-delegation key can be valid for up to 7 days. One is fetched for <see cref="DelegationKeyLifetime"/> and
/// reused for every link until fewer than a link's lifetime plus the clock-skew margin remain, so listing documents
/// doesn't call Azure once per file.
/// </remarks>
internal sealed class AzureBlobStorageService : IStorageService, IDisposable
{
    /// <summary>How long a fetched user-delegation key is valid.</summary>
    public static readonly TimeSpan DelegationKeyLifetime = TimeSpan.FromDays(1);

    /// <summary>Links start this much in the past, so a clock that runs a little behind Azure's still accepts them.</summary>
    public static readonly TimeSpan ClockSkewMargin = TimeSpan.FromMinutes(5);

    private readonly BlobServiceClient _serviceClient;
    private readonly BlobContainerClient _container;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _keyLock = new(1, 1);
    private UserDelegationKey? _delegationKey;

    public AzureBlobStorageService(IOptions<AzureBlobStorageOptions> options, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(options);
        var settings = options.Value;

        // In App Service this resolves to the managed identity; on a developer machine, to `az login` or the IDE.
        _serviceClient = new BlobServiceClient(settings.ServiceUri, new DefaultAzureCredential());
        _container = _serviceClient.GetBlobContainerClient(settings.ContainerName);
        _timeProvider = timeProvider;
    }

    public async Task UploadAsync(string path, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        var options = new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType },

            // Never overwrite: the path holds a new document id, so an existing blob means something is wrong.
            Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All },
        };

        await _container.GetBlobClient(path).UploadAsync(content, options, cancellationToken);
    }

    public async Task DeleteAsync(string path, CancellationToken cancellationToken = default) =>
        await _container.GetBlobClient(path).DeleteIfExistsAsync(cancellationToken: cancellationToken);

    public async Task<DownloadLink> GetDownloadLinkAsync(
        string path, string fileName, string contentType, TimeSpan lifetime, CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetUtcNow();
        var expiresAt = now + lifetime;
        var key = await GetDelegationKeyAsync(now, lifetime, cancellationToken);

        var sas = new BlobSasBuilder(BlobSasPermissions.Read, expiresAt)
        {
            BlobContainerName = _container.Name,
            BlobName = path,
            Resource = "b",
            StartsOn = now - ClockSkewMargin,

            // Overrides the response headers, so the browser shows the file in the new tab under its original name.
            ContentType = contentType,
            ContentDisposition = new ContentDisposition { Inline = true, FileName = fileName }.ToString(),
        };

        var uri = new BlobUriBuilder(_container.GetBlobClient(path).Uri)
        {
            Sas = sas.ToSasQueryParameters(key, _serviceClient.AccountName),
        }.ToUri();

        return new DownloadLink(uri, expiresAt);
    }

    public void Dispose() => _keyLock.Dispose();

    private async Task<UserDelegationKey> GetDelegationKeyAsync(DateTimeOffset now, TimeSpan linkLifetime, CancellationToken cancellationToken)
    {
        await _keyLock.WaitAsync(cancellationToken);
        try
        {
            if (_delegationKey is null || _delegationKey.SignedExpiresOn < now + linkLifetime + ClockSkewMargin)
            {
                var response = await _serviceClient.GetUserDelegationKeyAsync(
                    now - ClockSkewMargin, now + DelegationKeyLifetime, cancellationToken);
                _delegationKey = response.Value;
            }

            return _delegationKey;
        }
        finally
        {
            _keyLock.Release();
        }
    }
}
