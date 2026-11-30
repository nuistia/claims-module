using ClaimsModule.Application.Documents;

namespace ClaimsModule.Application.Tests.Documents;

/// <summary>The upload allowlist of spec 13 and the content checks of decisions.md B25.</summary>
public class FileTypesTests
{
    #region Find tests

    // Spec 13: PDF, JPEG, PNG, DOCX, XLSX, TXT and CSV are allowed.
    [Theory]
    [InlineData("report.pdf", FileTypes.Pdf, FileTypes.Pdf)]
    [InlineData("photo.jpg", FileTypes.Jpeg, FileTypes.Jpeg)]
    [InlineData("photo.jpeg", FileTypes.Jpeg, FileTypes.Jpeg)]
    [InlineData("scan.png", FileTypes.Png, FileTypes.Png)]
    [InlineData("letter.docx", FileTypes.Docx, FileTypes.Docx)]
    [InlineData("estimate.xlsx", FileTypes.Xlsx, FileTypes.Xlsx)]
    [InlineData("notes.txt", FileTypes.Text, FileTypes.Text)]
    [InlineData("items.csv", FileTypes.Csv, FileTypes.Csv)]
    [InlineData("items.csv", FileTypes.ExcelCsvAlias, FileTypes.Csv)]
    public void Find_AllowedType_ReturnsStoredContentType(string fileName, string declared, string expected)
    {
        Assert.Equal(expected, FileTypes.Find(fileName, declared)?.ContentType);
    }

    [Theory]
    [InlineData("REPORT.PDF", "Application/PDF")]
    [InlineData("notes.txt", "text/plain; charset=utf-8")]
    public void Find_CaseAndParameters_AreIgnored(string fileName, string declared)
    {
        Assert.NotNull(FileTypes.Find(fileName, declared));
    }

    [Theory]
    [InlineData("setup.exe", "application/octet-stream")]
    [InlineData("page.html", "text/html")]
    [InlineData("old.doc", "application/msword")]
    [InlineData("noextension", FileTypes.Pdf)]
    public void Find_TypeNotOnAllowlist_ReturnsNull(string fileName, string declared)
    {
        Assert.Null(FileTypes.Find(fileName, declared));
    }

    // The extension must belong to the declared type, so a renamed file is refused.
    [Theory]
    [InlineData("invoice.pdf", FileTypes.Png)]
    [InlineData("photo.png", FileTypes.Pdf)]
    [InlineData("letter.docx", FileTypes.Xlsx)]
    [InlineData("notes.txt", FileTypes.ExcelCsvAlias)]
    public void Find_ExtensionDoesNotMatchType_ReturnsNull(string fileName, string declared)
    {
        Assert.Null(FileTypes.Find(fileName, declared));
    }

    #endregion

    #region HasExpectedSignatureAsync tests

    [Theory]
    [InlineData(FileTypes.Pdf, new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31 })]
    [InlineData(FileTypes.Jpeg, new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 })]
    [InlineData(FileTypes.Png, new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00 })]
    [InlineData(FileTypes.Docx, new byte[] { 0x50, 0x4B, 0x03, 0x04, 0x14 })]
    [InlineData(FileTypes.Xlsx, new byte[] { 0x50, 0x4B, 0x03, 0x04, 0x14 })]
    public async Task HasExpectedSignature_MatchingBytes_ReturnsTrue(string contentType, byte[] content)
    {
        Assert.True(await FileTypes.HasExpectedSignatureAsync(new MemoryStream(content), TypeOf(contentType)));
    }

    [Theory]
    [InlineData(FileTypes.Pdf)]
    [InlineData(FileTypes.Jpeg)]
    [InlineData(FileTypes.Png)]
    [InlineData(FileTypes.Docx)]
    public async Task HasExpectedSignature_OtherBytes_ReturnsFalse(string contentType)
    {
        var content = new MemoryStream("plain text, not a binary file"u8.ToArray());

        Assert.False(await FileTypes.HasExpectedSignatureAsync(content, TypeOf(contentType)));
    }

    // Boundary: one byte short of the PNG signature.
    [Fact]
    public async Task HasExpectedSignature_ShorterThanSignature_ReturnsFalse()
    {
        var content = new MemoryStream([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A]);

        Assert.False(await FileTypes.HasExpectedSignatureAsync(content, TypeOf(FileTypes.Png)));
    }

    // Plain-text types have no magic bytes, so any content passes.
    [Theory]
    [InlineData(FileTypes.Text)]
    [InlineData(FileTypes.Csv)]
    public async Task HasExpectedSignature_TextType_ReturnsTrue(string contentType)
    {
        Assert.True(await FileTypes.HasExpectedSignatureAsync(new MemoryStream([0x00]), TypeOf(contentType)));
    }

    // The upload reads the stream again afterwards, from the start.
    [Fact]
    public async Task HasExpectedSignature_Always_RewindsTheStream()
    {
        var content = new MemoryStream([0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E]) { Position = 3 };

        await FileTypes.HasExpectedSignatureAsync(content, TypeOf(FileTypes.Pdf));

        Assert.Equal(0, content.Position);
    }

    #endregion

    private static AllowedFileType TypeOf(string contentType) =>
        FileTypes.Allowed.Single(t => t.ContentType == contentType);
}
