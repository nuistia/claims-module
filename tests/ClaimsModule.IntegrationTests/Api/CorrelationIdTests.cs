using System.Net.Http.Json;
using ClaimsModule.IntegrationTests.Infrastructure;

namespace ClaimsModule.IntegrationTests.Api;

/// <summary>Spec 14.2: every request has a correlation id, returned to the caller.</summary>
[Collection(ApiTestGroup.Name)]
public class CorrelationIdTests
{
    private const string HeaderName = "X-Correlation-ID";

    private readonly ClaimsApiFactory _factory;

    public CorrelationIdTests(ClaimsApiFactory factory)
    {
        _factory = factory;
    }

    #region CorrelationIdMiddleware tests

    [Fact]
    public async Task Request_WithGuidHeader_EchoesSameId()
    {
        using var client = _factory.CreateClient();
        var correlationId = Guid.NewGuid();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/token")
        {
            Content = JsonContent.Create(new { userName = "handler" }),
        };
        request.Headers.Add(HeaderName, correlationId.ToString());

        using var response = await client.SendAsync(request);

        Assert.Equal(correlationId.ToString(), Assert.Single(response.Headers.GetValues(HeaderName)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-guid")]
    public async Task Request_WithoutGuidHeader_ReturnsNewId(string? header)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        if (header is not null)
        {
            request.Headers.Add(HeaderName, header);
        }

        using var response = await client.SendAsync(request);

        string returned = Assert.Single(response.Headers.GetValues(HeaderName));
        Assert.True(Guid.TryParse(returned, out var id));
        Assert.NotEqual(Guid.Empty, id);
    }

    #endregion
}
