using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.Documents.Enums;
using ClaimsModule.Domain.Documents.Events;

namespace ClaimsModule.Domain.Tests.Documents;

public class ClaimDocumentTests
{
    private static readonly Guid ClaimId = Guid.NewGuid();

    private static ClaimDocument Upload(long size = 2_048, Func<Guid, string>? buildPath = null) => ClaimDocument.Create(
        ClaimId,
        DocumentType.PoliceReport,
        "police-report.pdf",
        "application/pdf",
        size,
        TestData.HandlerId,
        TestData.Now,
        notes: null,
        buildPath ?? (id => $"claim-documents/org/{ClaimId}/{id}-police-report.pdf"));

    #region Create tests

    // BR-D-01 / ARCHITECTURE 4.7: the path is built from the new document's id, so equal file names don't overwrite each other.
    [Fact]
    public void Create_BuildsBlobPathFromNewDocumentId()
    {
        Guid? idSeen = null;

        var document = Upload(buildPath: id =>
        {
            idSeen = id;
            return $"claim-documents/org/{ClaimId}/{id}-police-report.pdf";
        });

        Assert.Equal(document.Id, idSeen);
        Assert.Equal($"claim-documents/org/{ClaimId}/{document.Id}-police-report.pdf", document.BlobPath);
    }

    // Spec 9.7 metadata columns.
    [Fact]
    public void Create_StoresMetadata()
    {
        var document = Upload();

        Assert.Equal(ClaimId, document.ClaimId);
        Assert.Equal(DocumentType.PoliceReport, document.DocumentType);
        Assert.Equal("police-report.pdf", document.DocumentName);
        Assert.Equal("application/pdf", document.ContentType);
        Assert.Equal(2_048, document.FileSizeBytes);
        Assert.Equal(TestData.HandlerId, document.UploadedByUserId);
        Assert.Equal(TestData.Now, document.UploadedAt);
    }

    // BR-A-02 / spec 14.1 DOCUMENT_UPLOADED with RelatedEntityId = documentId.
    [Fact]
    public void Create_RaisesDocumentUploadedEvent()
    {
        var document = Upload();

        var uploaded = Assert.IsType<DocumentUploaded>(Assert.Single(document.DomainEvents));
        Assert.Equal(document.Id, uploaded.DocumentId);
        Assert.Equal(ClaimId, uploaded.ClaimId);
    }

    // A document has content. Boundary 1 byte, a random size, and 50 MB (the upload limit is checked by the validator, ARCHITECTURE 4.7).
    [Theory]
    [InlineData(1)]
    [InlineData(734_003)]
    [InlineData(52_428_800)]
    public void Create_PositiveFileSize_IsAccepted(long size)
    {
        Assert.Equal(size, Upload(size).FileSizeBytes);
    }

    // Boundary 0 and a negative size.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_ZeroOrNegativeFileSize_Throws(long size)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Upload(size));
    }

    // Spec 9.7: BlobPath is required.
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Create_BlankBlobPath_Throws(string path)
    {
        Assert.ThrowsAny<ArgumentException>(() => Upload(buildPath: _ => path));
    }

    #endregion
}
