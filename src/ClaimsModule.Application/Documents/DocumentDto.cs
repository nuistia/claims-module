using ClaimsModule.Domain.Documents.Enums;

namespace ClaimsModule.Application.Documents;

/// <summary>
/// A claim document as the Documents tab shows it (spec 11.3: name, type, upload date, uploader, file size), with a
/// download link that works for one hour (BR-D-02).
/// </summary>
public sealed class DocumentDto
{
    public Guid Id { get; init; }

    public Guid ClaimId { get; init; }

    public DocumentType DocumentType { get; init; }

    public string DocumentName { get; init; } = null!;

    public string ContentType { get; init; } = null!;

    public long FileSizeBytes { get; init; }

    public DateTimeOffset UploadedAt { get; init; }

    public Guid UploadedByUserId { get; init; }

    public string? UploadedByName { get; set; }

    public string? Notes { get; init; }

    public Uri DownloadUrl { get; set; } = null!;

    public DateTimeOffset DownloadUrlExpiresAt { get; set; }

    /// <summary>The storage path, used to make the link; not sent to clients.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string BlobPath { get; init; } = null!;
}
