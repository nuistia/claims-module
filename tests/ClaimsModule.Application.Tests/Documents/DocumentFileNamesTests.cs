using ClaimsModule.Application.Documents;

namespace ClaimsModule.Application.Tests.Documents;

/// <summary>File names in the storage path (BR-D-01: sanitised against path traversal) and the path itself.</summary>
public class DocumentFileNamesTests
{
    #region DisplayName tests

    // Browsers on Windows may send the whole client path.
    [Theory]
    [InlineData("report.pdf", "report.pdf")]
    [InlineData(@"C:\Users\ann\report.pdf", "report.pdf")]
    [InlineData("/home/ann/report.pdf", "report.pdf")]
    [InlineData("  report.pdf  ", "report.pdf")]
    [InlineData(@"folder\", "")]
    public void DisplayName_StripsFolderAndSpaces(string uploaded, string expected)
    {
        Assert.Equal(expected, DocumentFileNames.DisplayName(uploaded));
    }

    #endregion

    #region SafeName tests

    [Theory]
    [InlineData("report-2025_v1.pdf", "report-2025_v1.pdf")]
    [InlineData("police report (final).pdf", "police_report__final_.pdf")]
    [InlineData("Schadensmeldung_für_Ü.pdf", "Schadensmeldung_f_r__.pdf")]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData(@"..\..\web.config", "web.config")]
    [InlineData(".hidden.txt", "hidden.txt")]
    [InlineData("...", "file")]
    [InlineData("€€€", "file")]
    [InlineData("日本.pdf", "__.pdf")]
    public void SafeName_KeepsOnlyAllowedCharacters(string uploaded, string expected)
    {
        Assert.Equal(expected, DocumentFileNames.SafeName(uploaded));
    }

    // Boundary: exactly the maximum stays as it is.
    [Fact]
    public void SafeName_AtMaxLength_IsUnchanged()
    {
        string name = new string('a', DocumentFileNames.SafeNameMaxLength - ".pdf".Length) + ".pdf";

        Assert.Equal(name, DocumentFileNames.SafeName(name));
    }

    // Boundary: one character over is cut, and the extension is kept.
    [Fact]
    public void SafeName_OverMaxLength_IsCutKeepingExtension()
    {
        string name = new string('a', DocumentFileNames.SafeNameMaxLength - ".pdf".Length + 1) + ".pdf";

        string safe = DocumentFileNames.SafeName(name);

        Assert.Equal(DocumentFileNames.SafeNameMaxLength, safe.Length);
        Assert.EndsWith(".pdf", safe, StringComparison.Ordinal);
    }

    #endregion

    #region StoragePath tests

    // Spec 13's {organisationId}/{claimId}/{name}, with the document id before the name (decisions.md B25).
    [Fact]
    public void StoragePath_HasOrganisationClaimAndDocumentId()
    {
        var organizationId = Guid.NewGuid();
        var claimId = Guid.NewGuid();
        var documentId = Guid.NewGuid();

        string path = DocumentFileNames.StoragePath(organizationId, claimId, documentId, @"C:\scans\police report.pdf");

        Assert.Equal($"{organizationId}/{claimId}/{documentId}-police_report.pdf", path);
    }

    // The longest possible path fits the BlobPath column.
    [Fact]
    public void StoragePath_LongestName_FitsBlobPathColumn()
    {
        string path = DocumentFileNames.StoragePath(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new string('a', 1000) + ".pdf");

        Assert.True(path.Length <= Domain.Documents.ClaimDocument.BlobPathMaxLength);
    }

    #endregion
}
