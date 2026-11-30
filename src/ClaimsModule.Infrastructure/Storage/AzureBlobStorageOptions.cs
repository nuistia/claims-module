using System.ComponentModel.DataAnnotations;

namespace ClaimsModule.Infrastructure.Storage;

/// <summary>
/// The <c>AzureBlobStorage</c> section, used when <c>StorageProvider</c> is <c>AzureBlob</c>. In Azure the deploy sets
/// <c>AzureBlobStorage__ServiceUri</c>; there is no key or connection string, the managed identity signs in
/// (decisions.md Z5, Z11).
/// </summary>
public sealed class AzureBlobStorageOptions
{
    public const string SectionName = "AzureBlobStorage";

    /// <summary>The storage account's blob endpoint, for example <c>https://{account}.blob.core.windows.net/</c>.</summary>
    [Required]
    public Uri? ServiceUri { get; init; }

    [Required]
    public string ContainerName { get; init; } = StorageSettings.DocumentsContainerName;
}
