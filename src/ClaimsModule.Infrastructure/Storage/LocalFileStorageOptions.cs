using System.ComponentModel.DataAnnotations;

namespace ClaimsModule.Infrastructure.Storage;

/// <summary>
/// The <c>LocalFileStorage</c> section, used when <c>StorageProvider</c> is <c>LocalFileSystem</c>. Spec 13 stores
/// files under <c>/uploads/{organisationId}/{claimId}/</c>; a relative root is relative to the API's content root.
/// </summary>
public sealed class LocalFileStorageOptions
{
    public const string SectionName = "LocalFileStorage";

    public const string DefaultRootPath = "uploads";

    [Required]
    public string RootPath { get; init; } = DefaultRootPath;
}
