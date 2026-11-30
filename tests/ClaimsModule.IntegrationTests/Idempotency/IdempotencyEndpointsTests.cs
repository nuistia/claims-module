using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using ClaimsModule.API.Idempotency;
using ClaimsModule.IntegrationTests.Claims;
using ClaimsModule.IntegrationTests.Infrastructure;
using ClaimsModule.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.IntegrationTests.Idempotency;

/// <summary>
/// The Idempotency-Key header on write endpoints (spec 10: "all write operations are idempotent where an
/// Idempotency-Key header is provided"; decisions.md B26), against a real SQL Server.
/// </summary>
[Collection(ApiTestGroup.Name)]
public class IdempotencyEndpointsTests
{
    /// <summary>Enough concurrent requests to make the race real, few enough to keep the test fast.</summary>
    private const int ParallelRequests = 5;

    private static readonly byte[] PdfBytes = "%PDF-1.7\n1 0 obj\n<<>>\nendobj\n%%EOF"u8.ToArray();

    private readonly ClaimsApiFactory _factory;

    public IdempotencyEndpointsTests(ClaimsApiFactory factory)
    {
        _factory = factory;
    }

    #region Replay tests

    [Fact]
    public async Task CreateClaim_SameKeyTwice_CreatesOneClaimAndReplaysTheFirstResponse()
    {
        using var client = await SignInAsync("handler");
        string key = NewKey();
        int before = await ClaimCountAsync();

        using var first = await PostClaimAsync(client, key);
        using var second = await PostClaimAsync(client, key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.Equal(first.Headers.Location, second.Headers.Location);
        Assert.False(first.Headers.Contains(IdempotencyKey.ReplayedHeaderName));
        Assert.Equal("true", Assert.Single(second.Headers.GetValues(IdempotencyKey.ReplayedHeaderName)));
        Assert.Equal(before + 1, await ClaimCountAsync());
    }

    // Without the header nothing changes: two posts are two claims.
    [Fact]
    public async Task CreateClaim_NoKey_EveryRequestRuns()
    {
        using var client = await SignInAsync("handler");
        int before = await ClaimCountAsync();

        using var first = await PostClaimAsync(client, key: null);
        using var second = await PostClaimAsync(client, key: null);

        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(before + 2, await ClaimCountAsync());
    }

    // A 204 has no body; the replay is a 204 too.
    [Fact]
    public async Task UpdateNotes_SameKeyTwice_ReplaysNoContent()
    {
        using var client = await SignInAsync("handler");
        var claimId = await CreateClaimAsync(client);
        string key = NewKey();

        using var first = await SendAsync(client, HttpMethod.Put, $"/api/claims/{claimId}/notes", key, """{"notes":"Visit booked."}""");
        using var second = await SendAsync(client, HttpMethod.Put, $"/api/claims/{claimId}/notes", key, """{"notes":"Visit booked."}""");

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        Assert.True(second.Headers.Contains(IdempotencyKey.ReplayedHeaderName));
    }

    // Each send of a multipart form has a new random boundary; the retry must still be recognised.
    [Fact]
    public async Task UploadDocument_SameKeyTwice_StoresOneDocument()
    {
        using var client = await SignInAsync("handler");
        var claimId = await CreateClaimAsync(client);
        string key = NewKey();

        using var first = await UploadAsync(client, claimId, key);
        using var second = await UploadAsync(client, claimId, key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.True(second.Headers.Contains(IdempotencyKey.ReplayedHeaderName));
        var documents = await client.GetFromJsonAsync<List<object>>($"/api/claims/{claimId}/documents");
        Assert.Single(documents!);
    }

    #endregion

    #region Concurrency tests

    // The race the unique index exists for: several identical requests at once must create exactly one claim. Each
    // other request gets either the stored response (it arrived after the first finished) or 409 (it arrived while
    // the first was still running); none runs the command a second time.
    [Fact]
    public async Task CreateClaim_ParallelRequestsWithSameKey_CreateExactlyOneClaim()
    {
        using var client = await SignInAsync("handler");
        string key = NewKey();
        int before = await ClaimCountAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, ParallelRequests).Select(_ => PostClaimAsync(client, key)));

        try
        {
            Assert.All(responses, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }));
            var createdIds = await Task.WhenAll(responses
                .Where(r => r.StatusCode == HttpStatusCode.Created)
                .Select(async r => (await r.ReadJsonAsync()).GetProperty("id").GetGuid()));
            Assert.Single(createdIds.Distinct());
            Assert.Equal(before + 1, await ClaimCountAsync());
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    // A row left InProgress (the first request is still running, or the process stopped before storing its
    // response) answers 409, and the command is not run again (decisions.md B26).
    [Fact]
    public async Task CreateClaim_KeyStillInProgress_Returns409AndDoesNotRun()
    {
        using var client = await SignInAsync("handler");
        string key = NewKey();
        string body = ClaimBody();
        await InsertInProgressRowAsync("handler", key, HttpMethods.Post, "/api/claims", body);
        int before = await ClaimCountAsync();

        using var response = await SendAsync(client, HttpMethod.Post, "/api/claims", key, body);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty(IdempotencyKey.HeaderName, out _));
        Assert.Equal(before, await ClaimCountAsync());
    }

    #endregion

    #region Key reuse tests

    [Fact]
    public async Task CreateClaim_SameKeyDifferentBody_Returns422()
    {
        using var client = await SignInAsync("handler");
        string key = NewKey();
        using var first = await PostClaimAsync(client, key);

        using var second = await SendAsync(client, HttpMethod.Post, "/api/claims", key, ClaimBody(description: "A different loss."));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
        var json = await second.ReadJsonAsync();
        Assert.Equal("ValidationError", json.GetProperty("type").GetString());
        Assert.True(json.GetProperty("errors").TryGetProperty(IdempotencyKey.HeaderName, out _));
    }

    // The same key on another endpoint is a different request too.
    [Fact]
    public async Task SameKeyOnAnotherEndpoint_Returns422()
    {
        using var client = await SignInAsync("handler");
        var claimId = await CreateClaimAsync(client);
        string key = NewKey();
        using var first = await SendAsync(client, HttpMethod.Put, $"/api/claims/{claimId}/notes", key, """{"notes":"One."}""");

        using var second = await SendAsync(client, HttpMethod.Post, $"/api/claims/{claimId}/validate", key, string.Empty);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
    }

    // A failed request frees its key: the client fixes the body and sends it again with the same key.
    [Fact]
    public async Task CreateClaim_FirstAttemptFailedValidation_SameKeyCanBeUsedAgain()
    {
        using var client = await SignInAsync("handler");
        string key = NewKey();

        using var invalid = await SendAsync(client, HttpMethod.Post, "/api/claims", key, ClaimBody(description: string.Empty));
        using var fixedRequest = await PostClaimAsync(client, key);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.Created, fixedRequest.StatusCode);
        Assert.False(fixedRequest.Headers.Contains(IdempotencyKey.ReplayedHeaderName));
    }

    // Keys belong to a user: another user's identical request is their own and runs.
    [Fact]
    public async Task CreateClaim_SameKeyFromAnotherUser_RunsSeparately()
    {
        using var handler = await SignInAsync("handler");
        using var supervisor = await SignInAsync("supervisor");
        string key = NewKey();
        int before = await ClaimCountAsync();

        using var first = await PostClaimAsync(handler, key);
        using var second = await PostClaimAsync(supervisor, key);

        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.False(second.Headers.Contains(IdempotencyKey.ReplayedHeaderName));
        Assert.Equal(before + 2, await ClaimCountAsync());
    }

    #endregion

    #region Header format tests

    // Boundary values: 200 characters work, 201 don't; a space is not allowed.
    [Theory]
    [InlineData(IdempotencyKey.MaxLength, HttpStatusCode.Created)]
    [InlineData(IdempotencyKey.MaxLength + 1, HttpStatusCode.UnprocessableEntity)]
    public async Task CreateClaim_KeyLength_AcceptedUpToTheLimit(int length, HttpStatusCode expected)
    {
        using var client = await SignInAsync("handler");
        string key = (NewKey() + new string('k', length))[..length];

        using var response = await PostClaimAsync(client, key);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task CreateClaim_KeyWithSpace_Returns422WithoutRunning()
    {
        using var client = await SignInAsync("handler");
        int before = await ClaimCountAsync();

        using var response = await PostClaimAsync(client, "not a valid key");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty(IdempotencyKey.HeaderName, out _));
        Assert.Equal(before, await ClaimCountAsync());
    }

    // Signing in changes no state, so the header is ignored there.
    [Fact]
    public async Task GetToken_WithKey_IsNotRecorded()
    {
        using var client = _factory.CreateClient();
        string key = NewKey();

        using var first = await SendAsync(client, HttpMethod.Post, "/api/auth/token", key, """{"userName":"handler"}""");
        using var second = await SendAsync(client, HttpMethod.Post, "/api/auth/token", key, """{"userName":"supervisor"}""");

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.False(second.Headers.Contains(IdempotencyKey.ReplayedHeaderName));
    }

    #endregion

    private static string NewKey() => Guid.NewGuid().ToString();

    private Task<HttpClient> SignInAsync(string userName) => _factory.CreateClient().SignInAsAsync(userName);

    private static string ClaimBody(string? description = null)
    {
        var body = ClaimRequests.ValidBody(policyId: null);
        if (description is not null)
        {
            body["lossDescription"] = description;
        }

        return System.Text.Json.JsonSerializer.Serialize(body);
    }

    private static Task<HttpResponseMessage> PostClaimAsync(HttpClient client, string? key) =>
        SendAsync(client, HttpMethod.Post, "/api/claims", key, ClaimBody());

    private static async Task<Guid> CreateClaimAsync(HttpClient client) =>
        (await client.CreateClaimAsync(ClaimRequests.ValidBody(policyId: null))).GetProperty("id").GetGuid();

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string? key, string json)
    {
        using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative))
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        if (key is not null)
        {
            request.Headers.Add(IdempotencyKey.HeaderName, key);
        }

        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, Guid claimId, string key)
    {
        var file = new ByteArrayContent(PdfBytes);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("application/pdf");

        // A new MultipartFormDataContent gets a new random boundary, like a browser's second send.
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri($"/api/claims/{claimId}/documents", UriKind.Relative))
        {
            Content = new MultipartFormDataContent
            {
                { file, "file", "report.pdf" },
                { new StringContent("PoliceReport"), "documentType" },
            },
        };
        request.Headers.Add(IdempotencyKey.HeaderName, key);
        return await client.SendAsync(request);
    }

    private async Task<int> ClaimCountAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
        return await dbContext.Claims.IgnoreQueryFilters().CountAsync();
    }

    /// <summary>Simulates a first request that claimed the key and has not finished (or never will).</summary>
    private async Task InsertInProgressRowAsync(string userName, string key, string method, string path, string json)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(json));
        string hash = await RequestFingerprint.ComputeAsync(context.Request, CancellationToken.None);

        await using var scope = _factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
        await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO [IdempotentRequests] ([UserId], [IdempotencyKey], [RequestHash], [Status], [CreatedAt], [OrganizationEntityId])
            SELECT [AppUserId], {key}, {hash}, N'InProgress', SYSUTCDATETIME(), [OrganizationEntityId]
            FROM [AppUsers] WHERE [UserName] = {userName};
            """);
    }
}
