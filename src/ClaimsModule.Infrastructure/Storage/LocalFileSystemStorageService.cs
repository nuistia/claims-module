using System.Text.Json;
using ClaimsModule.Application.Abstractions.Storage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ClaimsModule.Infrastructure.Storage;

/// <summary>
/// The local fallback when Azure Blob Storage isn't configured (BR-D-03): files under
/// <c>{RootPath}/{organisationId}/{claimId}/</c> (spec 13). A download link points at
/// <see cref="LocalFileDownloadEndpoint"/> with a token that ASP.NET Core Data Protection signs and time-limits, the
/// local stand-in for a SAS URL. Only for development and tests; Azure uses <see cref="AzureBlobStorageService"/>.
/// </summary>
internal sealed class LocalFileSystemStorageService : IStorageService
{
    /// <summary>The Data Protection purpose; tokens made for anything else can't be read here.</summary>
    public const string TokenPurpose = "ClaimsModule.LocalFileDownloads";

    private readonly string _rootPath;
    private readonly ITimeLimitedDataProtector _protector;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly TimeProvider _timeProvider;

    public LocalFileSystemStorageService(
        IOptions<LocalFileStorageOptions> options,
        IHostEnvironment environment,
        IDataProtectionProvider dataProtection,
        IHttpContextAccessor httpContextAccessor,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);

        _rootPath = Path.GetFullPath(options.Value.RootPath, environment.ContentRootPath);
        _protector = dataProtection.CreateProtector(TokenPurpose).ToTimeLimitedDataProtector();
        _httpContextAccessor = httpContextAccessor;
        _timeProvider = timeProvider;
    }

    public async Task UploadAsync(string path, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        string fullPath = FullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        // CreateNew: never overwrite, like the Azure provider.
        await using var file = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(file, cancellationToken);
    }

    public Task DeleteAsync(string path, CancellationToken cancellationToken = default)
    {
        File.Delete(FullPath(path));
        return Task.CompletedTask;
    }

    public Task<DownloadLink> GetDownloadLinkAsync(
        string path, string fileName, string contentType, TimeSpan lifetime, CancellationToken cancellationToken = default)
    {
        var expiresAt = _timeProvider.GetUtcNow() + lifetime;
        string payload = JsonSerializer.Serialize(new LocalFileToken(path, fileName, contentType));
        string token = _protector.Protect(payload, expiresAt);

        var request = _httpContextAccessor.HttpContext?.Request
            ?? throw new InvalidOperationException("Local download links are made during an HTTP request.");
        var url = new Uri($"{request.Scheme}://{request.Host}{request.PathBase}{LocalFileDownloadEndpoint.RoutePrefix}/{token}");

        return Task.FromResult(new DownloadLink(url, expiresAt));
    }

    /// <summary>
    /// Reads a download token. Null when it was tampered with, made for another purpose or has expired
    /// (Data Protection checks the expiry against the system clock).
    /// </summary>
    public LocalFile? OpenToken(string token)
    {
        try
        {
            var file = JsonSerializer.Deserialize<LocalFileToken>(_protector.Unprotect(token, out _));
            return file is null ? null : new LocalFile(FullPath(file.Path), file.FileName, file.ContentType);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    /// <summary>The file's place on disk; throws if the path would lead outside the root folder.</summary>
    private string FullPath(string path)
    {
        string fullPath = Path.GetFullPath(Path.Combine(_rootPath, path));
        string rootWithSeparator = Path.EndsInDirectorySeparator(_rootPath) ? _rootPath : _rootPath + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootWithSeparator, StringComparison.Ordinal))
        {
            throw new ArgumentException("The path leads outside the storage folder.", nameof(path));
        }

        return fullPath;
    }

    private sealed record LocalFileToken(string Path, string FileName, string ContentType);
}

/// <summary>A file a valid download token points at.</summary>
internal sealed record LocalFile(string FullPath, string FileName, string ContentType);
