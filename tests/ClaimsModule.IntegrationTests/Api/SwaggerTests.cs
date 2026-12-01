using System.Net;
using ClaimsModule.IntegrationTests.Infrastructure;

namespace ClaimsModule.IntegrationTests.Api;

[Collection(ApiTestGroup.Name)]
public class SwaggerTests
{
    private readonly ClaimsApiFactory _factory;

    public SwaggerTests(ClaimsApiFactory factory)
    {
        _factory = factory;
    }

    #region Swagger tests

    // Swagger is open without a token, so reviewers can sign in from it (decisions.md A19).
    [Fact]
    public async Task SwaggerDocument_WithoutToken_ListsAuthEndpointsAndBearerScheme()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.True(body.GetProperty("paths").TryGetProperty("/api/auth/token", out _));
        Assert.True(body.GetProperty("components").GetProperty("securitySchemes").TryGetProperty("Bearer", out _));
    }

    // Decisions.md B26: write endpoints show the optional Idempotency-Key header; reads and sign-in don't.
    [Fact]
    public async Task SwaggerDocument_WriteEndpoints_ShowOptionalIdempotencyKeyHeader()
    {
        using var client = _factory.CreateClient();

        var paths = (await (await client.GetAsync("/swagger/v1/swagger.json")).ReadJsonAsync()).GetProperty("paths");

        Assert.True(HasIdempotencyHeader(paths.GetProperty("/api/claims").GetProperty("post")));
        Assert.False(HasIdempotencyHeader(paths.GetProperty("/api/claims").GetProperty("get")));
        Assert.False(HasIdempotencyHeader(paths.GetProperty("/api/auth/token").GetProperty("post")));
    }

    #endregion

    private static bool HasIdempotencyHeader(System.Text.Json.JsonElement operation) =>
        operation.TryGetProperty("parameters", out var parameters)
        && parameters.EnumerateArray().Any(p =>
            p.GetProperty("name").GetString() == "Idempotency-Key"
            && p.GetProperty("in").GetString() == "header"
            && !(p.TryGetProperty("required", out var required) && required.GetBoolean()));
}
