using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClaimsModule.Application.Documents;
using ClaimsModule.IntegrationTests.Claims;
using ClaimsModule.IntegrationTests.Infrastructure;

namespace ClaimsModule.IntegrationTests.Documents;

/// <summary>
/// <c>/api/claims/{id}/documents</c> (spec 10, 13) with the local storage provider: upload, list, download links, the
/// audit entry, the upload rules and the edit lock.
/// </summary>
[Collection(ApiTestGroup.Name)]
public class DocumentEndpointsTests
{
    private static readonly byte[] PdfBytes = "%PDF-1.7\n1 0 obj\n<<>>\nendobj\n%%EOF"u8.ToArray();

    private readonly ClaimsApiFactory _factory;

    public DocumentEndpointsTests(ClaimsApiFactory factory)
    {
        _factory = factory;
    }

    #region Upload tests

    // Spec 13: stored, a ClaimDocuments row, DOCUMENT_UPLOADED with RelatedEntityId = the document.
    [Fact]
    public async Task Upload_ValidPdf_Returns201AndAudits()
    {
        using var client = await SignInAsync();
        var claimId = await CreateClaimAsync(client);

        using var response = await UploadAsync(client, claimId, PdfBytes, "police report.pdf", FileTypes.Pdf, notes: "  From the officer.  ");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var document = await response.ReadJsonAsync();
        var documentId = document.GetProperty("id").GetGuid();
        Assert.Equal("police report.pdf", document.GetProperty("documentName").GetString());
        Assert.Equal("PoliceReport", document.GetProperty("documentType").GetString());
        Assert.Equal(FileTypes.Pdf, document.GetProperty("contentType").GetString());
        Assert.Equal(PdfBytes.Length, document.GetProperty("fileSizeBytes").GetInt64());
        Assert.Equal("From the officer.", document.GetProperty("notes").GetString());
        Assert.False(string.IsNullOrEmpty(document.GetProperty("uploadedByName").GetString()));
        Assert.False(document.TryGetProperty("blobPath", out _));

        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/claims/{claimId}");
        var audit = detail.GetProperty("recentAuditEntries").EnumerateArray()
            .Single(a => a.GetProperty("eventType").GetString() == "DOCUMENT_UPLOADED");
        Assert.Equal(documentId, audit.GetProperty("relatedEntityId").GetGuid());
        Assert.Equal(documentId, Assert.Single(detail.GetProperty("documents").EnumerateArray()).GetProperty("id").GetGuid());
    }

    // BR-D-02: the link works without the API's token, returns the same bytes, and opens inline under the file's name.
    [Fact]
    public async Task Upload_ReturnedLink_DownloadsSameBytesWithoutToken()
    {
        using var client = await SignInAsync();
        var claimId = await CreateClaimAsync(client);
        using var response = await UploadAsync(client, claimId, PdfBytes, "report.pdf", FileTypes.Pdf);
        var link = (await response.ReadJsonAsync()).GetProperty("downloadUrl").GetString()!;

        using var anonymous = _factory.CreateClient();
        using var download = await anonymous.GetAsync(new Uri(link));

        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(PdfBytes, await download.Content.ReadAsByteArrayAsync());
        Assert.Equal(FileTypes.Pdf, download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("report.pdf", download.Content.Headers.ContentDisposition?.FileName);
    }

    // decisions.md B25: the document id in the path keeps two files with the same name apart.
    [Fact]
    public async Task Upload_SameNameTwice_KeepsBothFiles()
    {
        using var client = await SignInAsync();
        var claimId = await CreateClaimAsync(client);
        byte[] first = "first version"u8.ToArray();
        byte[] second = "second version"u8.ToArray();

        using var firstResponse = await UploadAsync(client, claimId, first, "notes.txt", FileTypes.Text);
        using var secondResponse = await UploadAsync(client, claimId, second, "notes.txt", FileTypes.Text);

        using var anonymous = _factory.CreateClient();
        Assert.Equal(first, await anonymous.GetByteArrayAsync(await LinkAsync(firstResponse)));
        Assert.Equal(second, await anonymous.GetByteArrayAsync(await LinkAsync(secondResponse)));
    }

    // Windows browsers send a .csv as application/vnd.ms-excel; it is stored as text/csv.
    [Fact]
    public async Task Upload_CsvWithExcelType_StoresTextCsv()
    {
        using var client = await SignInAsync();
        var claimId = await CreateClaimAsync(client);

        using var response = await UploadAsync(client, claimId, "item,amount\nbumper,1200\n"u8.ToArray(), "items.csv", FileTypes.ExcelCsvAlias);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(FileTypes.Csv, (await response.ReadJsonAsync()).GetProperty("contentType").GetString());
    }

    [Fact]
    public async Task Upload_TypeNotAllowed_Returns422()
    {
        using var client = await SignInAsync();
        var claimId = await CreateClaimAsync(client);

        using var response = await UploadAsync(client, claimId, [0x4D, 0x5A, 0x90, 0x00], "setup.exe", "application/octet-stream");

        await AssertErrorAsync(response, HttpStatusCode.UnprocessableEntity, "File", "This file type isn't allowed");
    }

    // decisions.md B25: a text file renamed to .pdf is refused by its first bytes.
    [Fact]
    public async Task Upload_ContentNotMatchingType_Returns422()
    {
        using var client = await SignInAsync();
        var claimId = await CreateClaimAsync(client);

        using var response = await UploadAsync(client, claimId, "just text"u8.ToArray(), "invoice.pdf", FileTypes.Pdf);

        await AssertErrorAsync(response, HttpStatusCode.UnprocessableEntity, "File", "doesn't match its type");
    }

    // Boundary: one byte over 50 MB reaches the validator and gets the spec 10.4 body (spec 13).
    [Fact]
    public async Task Upload_OneByteOverSizeLimit_Returns422()
    {
        using var client = await SignInAsync();
        var claimId = await CreateClaimAsync(client);
        var content = new byte[DocumentRules.MaxFileSizeBytes + 1];
        PdfBytes.CopyTo(content, 0);

        using var response = await UploadAsync(client, claimId, content, "large.pdf", FileTypes.Pdf);

        await AssertErrorAsync(response, HttpStatusCode.UnprocessableEntity, "File", $"at most {DocumentRules.MaxFileSizeMegabytes} MB");
    }

    // Beyond the request limit the server stops reading the form, which model binding reports as 400.
    [Fact]
    public async Task Upload_OverRequestLimit_Returns400()
    {
        using var client = await SignInAsync();
        var claimId = await CreateClaimAsync(client);
        var content = new byte[DocumentRules.MaxUploadRequestBytes + 1];

        using var response = await UploadAsync(client, claimId, content, "huge.pdf", FileTypes.Pdf);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Request", out _));
    }

    [Fact]
    public async Task Upload_NoFileAndNoType_Returns422ForBoth()
    {
        using var client = await SignInAsync();
        var claimId = await CreateClaimAsync(client);
        using var form = new MultipartFormDataContent { { new StringContent("no file here"), "notes" } };

        using var response = await client.PostAsync(new Uri($"/api/claims/{claimId}/documents", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("File", out _));
        Assert.True(errors.TryGetProperty("DocumentType", out _));
    }

    // decisions.md B14, B25: a Withdrawn claim takes no new documents, but its list still loads.
    [Fact]
    public async Task Upload_WithdrawnClaim_Returns422Locked()
    {
        using var client = await SignInAsync();
        var claimId = await CreateClaimAsync(client);
        using (var open = await client.PutAsJsonAsync($"/api/claims/{claimId}/status", new { targetStatus = "Open" }))
        {
            Assert.Equal(HttpStatusCode.NoContent, open.StatusCode);
        }

        using (var withdraw = await client.PutAsJsonAsync(
            $"/api/claims/{claimId}/status", new { targetStatus = "Withdrawn", reason = "Claimant withdrew in writing." }))
        {
            Assert.Equal(HttpStatusCode.NoContent, withdraw.StatusCode);
        }

        using var response = await UploadAsync(client, claimId, PdfBytes, "late.pdf", FileTypes.Pdf);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Claim.Locked", out _));
        using var list = await client.GetAsync(new Uri($"/api/claims/{claimId}/documents", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
    }

    [Fact]
    public async Task Upload_UnknownClaim_Returns404()
    {
        using var client = await SignInAsync();

        using var response = await UploadAsync(client, Guid.NewGuid(), PdfBytes, "report.pdf", FileTypes.Pdf);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Upload_NotSignedIn_Returns401()
    {
        using var client = _factory.CreateClient();

        using var response = await UploadAsync(client, Guid.NewGuid(), PdfBytes, "report.pdf", FileTypes.Pdf);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    #endregion

    #region List tests

    // Spec 10: each document has a 1-hour download link; newest first.
    [Fact]
    public async Task List_TwoDocuments_NewestFirstWithOneHourLinks()
    {
        using var client = await SignInAsync();
        var claimId = await CreateClaimAsync(client);
        using (await UploadAsync(client, claimId, PdfBytes, "first.pdf", FileTypes.Pdf))
        using (await UploadAsync(client, claimId, "second"u8.ToArray(), "second.txt", FileTypes.Text))
        {
        }

        var before = DateTimeOffset.UtcNow;
        var documents = await client.GetFromJsonAsync<JsonElement>($"/api/claims/{claimId}/documents");

        var names = documents.EnumerateArray().Select(d => d.GetProperty("documentName").GetString()).ToList();
        Assert.Equal(["second.txt", "first.pdf"], names);
        foreach (var document in documents.EnumerateArray())
        {
            Assert.False(string.IsNullOrEmpty(document.GetProperty("downloadUrl").GetString()));
            var expiresAt = document.GetProperty("downloadUrlExpiresAt").GetDateTimeOffset();
            Assert.InRange(expiresAt - before, DocumentRules.DownloadLinkLifetime - TimeSpan.FromMinutes(1), DocumentRules.DownloadLinkLifetime + TimeSpan.FromMinutes(1));
        }
    }

    [Fact]
    public async Task List_ClaimWithoutDocuments_ReturnsEmpty()
    {
        using var client = await SignInAsync();
        var claimId = await CreateClaimAsync(client);

        var documents = await client.GetFromJsonAsync<JsonElement>($"/api/claims/{claimId}/documents");

        Assert.Equal(0, documents.GetArrayLength());
    }

    [Fact]
    public async Task List_UnknownClaim_Returns404()
    {
        using var client = await SignInAsync();

        using var response = await client.GetAsync(new Uri($"/api/claims/{Guid.NewGuid()}/documents", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    #region DownloadUrl tests

    [Fact]
    public async Task DownloadUrl_ExistingDocument_ReturnsWorkingLink()
    {
        using var client = await SignInAsync();
        var claimId = await CreateClaimAsync(client);
        using var uploaded = await UploadAsync(client, claimId, PdfBytes, "report.pdf", FileTypes.Pdf);
        var documentId = (await uploaded.ReadJsonAsync()).GetProperty("id").GetGuid();

        var link = await client.GetFromJsonAsync<JsonElement>($"/api/claims/{claimId}/documents/{documentId}/download-url");

        using var anonymous = _factory.CreateClient();
        Assert.Equal(PdfBytes, await anonymous.GetByteArrayAsync(new Uri(link.GetProperty("url").GetString()!)));
        Assert.True(link.GetProperty("expiresAt").GetDateTimeOffset() > DateTimeOffset.UtcNow);
    }

    // A document id from another claim is not found on this one.
    [Fact]
    public async Task DownloadUrl_DocumentOfAnotherClaim_Returns404()
    {
        using var client = await SignInAsync();
        var claimId = await CreateClaimAsync(client);
        var otherClaimId = await CreateClaimAsync(client);
        using var uploaded = await UploadAsync(client, otherClaimId, PdfBytes, "report.pdf", FileTypes.Pdf);
        var documentId = (await uploaded.ReadJsonAsync()).GetProperty("id").GetGuid();

        using var response = await client.GetAsync(new Uri($"/api/claims/{claimId}/documents/{documentId}/download-url", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Document.NotFound", out _));
    }

    // The local link's token is signed: a changed token finds nothing.
    [Fact]
    public async Task LocalLink_TamperedToken_Returns404()
    {
        using var client = await SignInAsync();
        var claimId = await CreateClaimAsync(client);
        using var uploaded = await UploadAsync(client, claimId, PdfBytes, "report.pdf", FileTypes.Pdf);
        string link = await LinkAsync(uploaded);
        string tampered = link[..^4] + (link.EndsWith("AAAA", StringComparison.Ordinal) ? "BBBB" : "AAAA");

        using var anonymous = _factory.CreateClient();
        using var response = await anonymous.GetAsync(new Uri(tampered));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    private Task<HttpClient> SignInAsync() => _factory.CreateClient().SignInAsAsync("handler");

    private static async Task<Guid> CreateClaimAsync(HttpClient client) =>
        (await client.CreateClaimAsync(ClaimRequests.ValidBody(policyId: null))).GetProperty("id").GetGuid();

    private static Task<HttpResponseMessage> UploadAsync(
        HttpClient client, Guid claimId, byte[] content, string fileName, string contentType, string? notes = null)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);

        var form = new MultipartFormDataContent
        {
            { file, "file", fileName },
            { new StringContent("PoliceReport"), "documentType" },
        };
        if (notes is not null)
        {
            form.Add(new StringContent(notes), "notes");
        }

        return client.PostAsync(new Uri($"/api/claims/{claimId}/documents", UriKind.Relative), form);
    }

    private static async Task<string> LinkAsync(HttpResponseMessage uploaded) =>
        (await uploaded.ReadJsonAsync()).GetProperty("downloadUrl").GetString()!;

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string field, string messagePart)
    {
        Assert.Equal(status, response.StatusCode);
        var messages = (await response.ReadJsonAsync()).GetProperty("errors").GetProperty(field).EnumerateArray().Select(m => m.GetString());
        Assert.Contains(messages, m => m!.Contains(messagePart, StringComparison.Ordinal));
    }
}
