using System.Text;
using ClaimsModule.API.Idempotency;
using Microsoft.AspNetCore.Http;

namespace ClaimsModule.IntegrationTests.Idempotency;

/// <summary>What counts as "the same request" for an Idempotency-Key (decisions.md B26). No host, no database.</summary>
public class RequestFingerprintTests
{
    private const string Body = """{"notes":"hello"}""";

    #region ComputeAsync tests

    [Fact]
    public async Task ComputeAsync_SameRequest_SameHash()
    {
        Assert.Equal(await HashAsync("PUT", "/api/claims/1/notes", Body), await HashAsync("PUT", "/api/claims/1/notes", Body));
    }

    [Theory]
    [InlineData("POST", "/api/claims/1/notes", Body)]
    [InlineData("PUT", "/api/claims/2/notes", Body)]
    [InlineData("PUT", "/api/claims/1/notes", """{"notes":"hello!"}""")]
    public async Task ComputeAsync_DifferentMethodPathOrBody_DifferentHash(string method, string path, string body)
    {
        Assert.NotEqual(await HashAsync("PUT", "/api/claims/1/notes", Body), await HashAsync(method, path, body));
    }

    // Model binding reads the body after the filter, so the filter must leave it at the start.
    [Fact]
    public async Task ComputeAsync_JsonBody_LeavesBodyReadable()
    {
        var context = Request("PUT", "/api/claims/1/notes", Body, "application/json");

        await RequestFingerprint.ComputeAsync(context.Request, CancellationToken.None);

        using var reader = new StreamReader(context.Request.Body);
        Assert.Equal(Body, await reader.ReadToEndAsync());
    }

    // A browser picks a new multipart boundary on every send; the same form must still match its retry.
    [Fact]
    public async Task ComputeAsync_SameFormWithDifferentBoundary_SameHash()
    {
        Assert.Equal(await FormHashAsync("boundary-one", "file content"), await FormHashAsync("boundary-two", "file content"));
    }

    [Fact]
    public async Task ComputeAsync_FormWithDifferentFileContent_DifferentHash()
    {
        Assert.NotEqual(await FormHashAsync("boundary", "file content"), await FormHashAsync("boundary", "other content"));
    }

    #endregion

    private static Task<string> HashAsync(string method, string path, string body) =>
        RequestFingerprint.ComputeAsync(Request(method, path, body, "application/json").Request, CancellationToken.None);

    private static Task<string> FormHashAsync(string boundary, string fileContent)
    {
        string body =
            $"--{boundary}\r\n" +
            "Content-Disposition: form-data; name=\"documentType\"\r\n\r\nPoliceReport\r\n" +
            $"--{boundary}\r\n" +
            "Content-Disposition: form-data; name=\"file\"; filename=\"report.txt\"\r\nContent-Type: text/plain\r\n\r\n" +
            $"{fileContent}\r\n" +
            $"--{boundary}--\r\n";

        var context = Request("POST", "/api/claims/1/documents", body, $"multipart/form-data; boundary={boundary}");
        return RequestFingerprint.ComputeAsync(context.Request, CancellationToken.None);
    }

    private static DefaultHttpContext Request(string method, string path, string body, string contentType)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Request.ContentType = contentType;
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        return context;
    }
}
