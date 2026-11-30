namespace ClaimsModule.Infrastructure.Storage.Enums;

/// <summary>Where document files are kept: the <c>StorageProvider</c> setting (spec 13, BR-D-03).</summary>
public enum StorageProvider
{
    /// <summary>A folder on the API's disk, for local development and tests.</summary>
    LocalFileSystem,

    /// <summary>Azure Blob Storage, signed in with the App Service managed identity.</summary>
    AzureBlob,
}
