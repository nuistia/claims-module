using System.Net;
using System.Net.Http.Json;
using ClaimsModule.IntegrationTests.Infrastructure;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ClaimsModule.IntegrationTests.Auth;

[Collection(ApiTestGroup.Name)]
public class AuthEndpointsTests
{
    private readonly ClaimsApiFactory _factory;

    public AuthEndpointsTests(ClaimsApiFactory factory)
    {
        _factory = factory;
    }

    #region GetToken tests

    // Spec 3: one mock user per role; the token carries sub, name, role and org (ARCHITECTURE.md 4.8).
    [Theory]
    [InlineData("handler", "Handler")]
    [InlineData("supervisor", "Supervisor")]
    [InlineData("manager", "Manager")]
    public async Task GetToken_SeededUser_ReturnsSignedTokenWithRole(string userName, string role)
    {
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/auth/token", new { userName });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal(userName, body.GetProperty("user").GetProperty("userName").GetString());
        Assert.Equal(role, body.GetProperty("user").GetProperty("role").GetString());

        var token = new JsonWebToken(body.GetProperty("accessToken").GetString());
        Assert.Equal(body.GetProperty("user").GetProperty("id").GetString(), token.Subject);
        Assert.Equal(role, token.GetClaim("role").Value);
        Assert.True(Guid.TryParse(token.GetClaim("org").Value, out _));
        Assert.True(body.GetProperty("expiresAt").GetDateTimeOffset() > DateTimeOffset.UtcNow);
    }

    // Spec 10.4: the 422 body groups messages by field.
    [Fact]
    public async Task GetToken_UnknownUser_Returns422WithUserNameError()
    {
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/auth/token", new { userName = "nobody" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.ReadJsonAsync();
        Assert.Equal("ValidationError", body.GetProperty("type").GetString());
        Assert.Equal("One or more validation errors occurred.", body.GetProperty("title").GetString());
        Assert.Equal(422, body.GetProperty("status").GetInt32());
        Assert.Equal("No active user with this user name.", body.GetProperty("errors").GetProperty("UserName")[0].GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("traceId").GetString()));
    }

    // The validation behaviour stops the request before the handler.
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public async Task GetToken_BlankUserName_Returns422FromValidator(string? userName)
    {
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/auth/token", new { userName });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("User name is required.", body.GetProperty("errors").GetProperty("UserName")[0].GetString());
    }

    // A body MVC can't read is a 400 in the same shape (decisions.md A18).
    [Fact]
    public async Task GetToken_MalformedJson_Returns400InSameShape()
    {
        using var client = _factory.CreateClient();
        using var content = new StringContent("{ not json", System.Text.Encoding.UTF8, "application/json");

        using var response = await client.PostAsync("/api/auth/token", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("BadRequest", body.GetProperty("type").GetString());
        Assert.True(body.GetProperty("errors").EnumerateObject().Any());
    }

    #endregion

    #region GetCurrentUser tests

    [Fact]
    public async Task GetCurrentUser_WithToken_ReturnsSignedInUser()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("supervisor");

        using var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("supervisor", body.GetProperty("userName").GetString());
        Assert.Equal("Supervisor", body.GetProperty("role").GetString());
    }

    // Every endpoint needs a signed-in user unless it says [AllowAnonymous].
    [Fact]
    public async Task GetCurrentUser_WithoutToken_Returns401WithProblemBody()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal(401, body.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task GetCurrentUser_WithTamperedToken_Returns401()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        string token = client.DefaultRequestHeaders.Authorization!.Parameter!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token[..^2] + (token[^2] == 'A' ? "BB" : "AA"));

        using var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    #endregion
}
