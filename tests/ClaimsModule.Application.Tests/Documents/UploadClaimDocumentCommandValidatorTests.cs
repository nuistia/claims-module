using ClaimsModule.Application.Documents;
using ClaimsModule.Application.Documents.UploadClaimDocument;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.Documents.Enums;
using FluentValidation.Results;

namespace ClaimsModule.Application.Tests.Documents;

/// <summary>Spec 13 upload rules: type, 50 MB limit, allowlist and matching content (decisions.md B25).</summary>
public class UploadClaimDocumentCommandValidatorTests
{
    private static readonly byte[] PdfHeader = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x37];

    #region UploadClaimDocumentCommandValidator tests

    [Fact]
    public async Task Validate_CompletePdf_IsValid()
    {
        Assert.True((await ValidateAsync(Command(Pdf()))).IsValid);
    }

    [Fact]
    public async Task Validate_TypeMissing_Fails()
    {
        Assert.Equal("Document.Type.Required", await SingleErrorCodeAsync(Command(Pdf(), type: null)));
    }

    [Fact]
    public async Task Validate_TypeOutOfRange_Fails()
    {
        Assert.Equal("Document.Type.Invalid", await SingleErrorCodeAsync(Command(Pdf(), type: (DocumentType)99)));
    }

    [Fact]
    public async Task Validate_FileMissing_Fails()
    {
        Assert.Equal("Document.File.Required", await SingleErrorCodeAsync(Command(file: null)));
    }

    // Boundary: notes at the limit pass, one over fails (spaces around them don't count).
    [Fact]
    public async Task Validate_NotesAtLimit_IsValid()
    {
        string notes = $"  {new string('n', ClaimDocument.NotesMaxLength)}  ";

        Assert.True((await ValidateAsync(Command(Pdf(), notes: notes))).IsValid);
    }

    [Fact]
    public async Task Validate_NotesOverLimit_Fails()
    {
        string notes = new('n', ClaimDocument.NotesMaxLength + 1);

        Assert.Equal("Document.Notes.TooLong", await SingleErrorCodeAsync(Command(Pdf(), notes: notes)));
    }

    // Boundary: exactly 50 MB passes, one byte more fails (spec 13).
    [Fact]
    public async Task Validate_FileAtSizeLimit_IsValid()
    {
        Assert.True((await ValidateAsync(Command(Pdf(length: DocumentRules.MaxFileSizeBytes)))).IsValid);
    }

    [Fact]
    public async Task Validate_FileOverSizeLimit_Fails()
    {
        Assert.Equal("Document.File.TooLarge", await SingleErrorCodeAsync(Command(Pdf(length: DocumentRules.MaxFileSizeBytes + 1))));
    }

    [Fact]
    public async Task Validate_EmptyFile_Fails()
    {
        Assert.Equal("Document.File.Empty", await SingleErrorCodeAsync(Command(Pdf(length: 0))));
    }

    [Fact]
    public async Task Validate_NoFileName_Fails()
    {
        Assert.Equal("Document.File.NameRequired", await SingleErrorCodeAsync(Command(Pdf(fileName: @"C:\scans\"))));
    }

    // Boundary: a name at the column length passes, one longer fails.
    [Fact]
    public async Task Validate_FileNameAtLimit_IsValid()
    {
        string name = new string('a', ClaimDocument.DocumentNameMaxLength - ".pdf".Length) + ".pdf";

        Assert.True((await ValidateAsync(Command(Pdf(fileName: name)))).IsValid);
    }

    [Fact]
    public async Task Validate_FileNameOverLimit_Fails()
    {
        string name = new string('a', ClaimDocument.DocumentNameMaxLength - ".pdf".Length + 1) + ".pdf";

        Assert.Equal("Document.File.NameTooLong", await SingleErrorCodeAsync(Command(Pdf(fileName: name))));
    }

    [Fact]
    public async Task Validate_TypeNotAllowed_Fails()
    {
        var file = new UploadedFile("setup.exe", "application/octet-stream", 2, new MemoryStream([0x4D, 0x5A]));

        Assert.Equal("Document.File.TypeNotAllowed", await SingleErrorCodeAsync(Command(file)));
    }

    // A text file renamed to .pdf: the declared type is allowed, the content isn't a PDF.
    [Fact]
    public async Task Validate_ContentDoesNotMatchType_Fails()
    {
        byte[] text = "not really a pdf"u8.ToArray();
        var file = new UploadedFile("invoice.pdf", FileTypes.Pdf, text.Length, new MemoryStream(text));

        Assert.Equal("Document.File.ContentMismatch", await SingleErrorCodeAsync(Command(file)));
    }

    // Errors are keyed by the form field, as in spec 10.4.
    [Fact]
    public async Task Validate_FileError_IsKeyedByFile()
    {
        var result = await ValidateAsync(Command(Pdf(length: 0)));

        Assert.Equal(nameof(UploadClaimDocumentCommand.File), Assert.Single(result.Errors).PropertyName);
    }

    #endregion

    private static UploadClaimDocumentCommand Command(
        UploadedFile? file, DocumentType? type = DocumentType.PoliceReport, string? notes = null) =>
        new(Guid.NewGuid(), type, notes, file);

    /// <summary>A PDF header; the declared length is what the size rules see, the stream stays small.</summary>
    private static UploadedFile Pdf(long? length = null, string fileName = "police-report.pdf") =>
        new(fileName, FileTypes.Pdf, length ?? PdfHeader.Length, new MemoryStream(PdfHeader));

    private static Task<ValidationResult> ValidateAsync(UploadClaimDocumentCommand command) =>
        new UploadClaimDocumentCommandValidator().ValidateAsync(command);

    private static async Task<string> SingleErrorCodeAsync(UploadClaimDocumentCommand command) =>
        Assert.Single((await ValidateAsync(command)).Errors).ErrorCode;
}
