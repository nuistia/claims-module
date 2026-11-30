namespace ClaimsModule.Infrastructure.Storage;

/// <summary>The top-level key that picks the provider, named as in spec 13: <c>StorageProvider: AzureBlob | LocalFileSystem</c>.</summary>
public static class StorageSettings
{
    public const string ProviderKey = "StorageProvider";

    /// <summary>The container (Azure) or first folder (local) that holds claim documents (spec 13).</summary>
    public const string DocumentsContainerName = "claim-documents";
}
