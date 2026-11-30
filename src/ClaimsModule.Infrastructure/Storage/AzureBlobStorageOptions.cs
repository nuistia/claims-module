using System.ComponentModel.DataAnnotations;

namespace ClaimsModule.Infrastructure.Storage;

/// <summary>
/// The <c>BlobStorage</c> section, used when <c>StorageProvider</c> is <c>AzureBlob</c>. In Azure the deploy sets
/// <c>BlobStorage__ServiceUri</c>; there is no key or connection string, the managed identity signs in
/// (decisions.md Z5, Z11). Not <c>AzureBlobStorage</c>: App Service refuses app settings with that name (decisions.md B25).
/// </summary>
public sealed class AzureBlobStorageOptions
{
    public const string SectionName = "BlobStorage";

    /// <summary>The storage account's blob endpoint, for example <c>https://{account}.blob.core.windows.net/</c>.</summary>
    [Required]
    public Uri? ServiceUri { get; init; }

    [Required]
    public string ContainerName { get; init; } = StorageSettings.DocumentsContainerName;
}
