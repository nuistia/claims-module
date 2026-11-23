using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Documents.Enums;
using ClaimsModule.Domain.Documents.Events;

namespace ClaimsModule.Domain.Documents;

/// <summary>
/// Metadata of a document attached to a claim (spec 9.7). The bytes live in blob storage.
/// Its own aggregate: no rule ties a document to other claim data, so uploads don't load or lock the claim.
/// </summary>
public sealed class ClaimDocument : AggregateRoot
{
    public const int DocumentNameMaxLength = 255;
    public const int BlobPathMaxLength = 500;
    public const int ContentTypeMaxLength = 100;
    public const int NotesMaxLength = 500;

    private ClaimDocument()
    {
        // For EF Core.
    }

    private ClaimDocument(
        Guid claimId,
        DocumentType documentType,
        string documentName,
        string contentType,
        long fileSizeBytes,
        Guid uploadedByUserId,
        DateTimeOffset uploadedAt,
        string? notes)
    {
        ClaimId = claimId;
        DocumentType = documentType;
        DocumentName = documentName;
        ContentType = contentType;
        FileSizeBytes = fileSizeBytes;
        UploadedByUserId = uploadedByUserId;
        UploadedAt = uploadedAt;
        Notes = notes;
    }

    public Guid ClaimId { get; private set; }

    public DocumentType DocumentType { get; private set; }

    /// <summary>The file name as uploaded, for display.</summary>
    public string DocumentName { get; private set; } = null!;

    /// <summary>Full path in blob storage. Includes the document id, so equal file names never overwrite each other.</summary>
    public string BlobPath { get; private set; } = null!;

    public string ContentType { get; private set; } = null!;

    public long FileSizeBytes { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }

    public Guid UploadedByUserId { get; private set; }

    public string? Notes { get; private set; }

    /// <param name="claimId">The claim the document belongs to.</param>
    /// <param name="documentType">The kind of document.</param>
    /// <param name="documentName">The original file name shown to users; required.</param>
    /// <param name="contentType">The file's MIME type; required.</param>
    /// <param name="fileSizeBytes">The file size in bytes; must be greater than zero.</param>
    /// <param name="uploadedByUserId">The user who uploaded the file.</param>
    /// <param name="now">The current time (UTC); stored as the upload time.</param>
    /// <param name="notes">Optional notes from the uploader.</param>
    /// <param name="buildBlobPath">
    /// Builds the storage path from the new document's id, which only exists once the document does
    /// (ARCHITECTURE.md, section 4.7).
    /// </param>
    public static ClaimDocument Create(
        Guid claimId,
        DocumentType documentType,
        string documentName,
        string contentType,
        long fileSizeBytes,
        Guid uploadedByUserId,
        DateTimeOffset now,
        string? notes,
        Func<Guid, string> buildBlobPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fileSizeBytes);
        ArgumentNullException.ThrowIfNull(buildBlobPath);

        var document = new ClaimDocument(
            claimId, documentType, documentName, contentType, fileSizeBytes, uploadedByUserId, now, notes);

        string blobPath = buildBlobPath(document.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(blobPath, nameof(buildBlobPath));
        document.BlobPath = blobPath;

        document.RaiseDomainEvent(new DocumentUploaded(claimId, document.Id, documentName, now));
        return document;
    }
}
