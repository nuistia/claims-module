using System.Net.Mime;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Infrastructure.Storage;

/// <summary>
/// Serves files of the local storage provider for its signed links, standing in for Blob storage's own download URL
/// (spec 13: "Return a local URL for download"). It exists only when <c>StorageProvider</c> is <c>LocalFileSystem</c>.
/// It is anonymous, like a SAS URL: the browser opens it in a new tab without the Bearer token, and the signed,
/// time-limited token is the permission (decisions.md B25).
/// </summary>
public static class LocalFileDownloadEndpoint
{
    public const string RoutePrefix = "/api/local-files";

    /// <summary>Maps <c>GET /api/local-files/{token}</c> when the local provider is in use; does nothing otherwise.</summary>
    public static IEndpointRouteBuilder MapLocalFileDownloads(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        if (endpoints.ServiceProvider.GetService<LocalFileSystemStorageService>() is null)
        {
            return endpoints;
        }

        endpoints.MapGet(RoutePrefix + "/{token}", Download)
            .AllowAnonymous()
            .ExcludeFromDescription();

        return endpoints;
    }

    private static IResult Download(string token, LocalFileSystemStorageService storage, HttpContext httpContext)
    {
        var file = storage.OpenToken(token);
        if (file is null || !File.Exists(file.FullPath))
        {
            return Results.NotFound();
        }

        httpContext.Response.Headers.ContentDisposition = new ContentDisposition { Inline = true, FileName = file.FileName }.ToString();
        return Results.File(file.FullPath, file.ContentType);
    }
}
