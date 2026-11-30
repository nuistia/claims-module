using System.Net;
using ClaimsModule.IntegrationTests.Infrastructure;

namespace ClaimsModule.IntegrationTests.BackgroundJobs;

/// <summary>The Hangfire dashboard is for Managers only; a browser signs in once with the token in the query string.</summary>
[Collection(ApiTestGroup.Name)]
public class HangfireDashboardTests
{
    private const string Dashboard = "/hangfire";

    private readonly ClaimsApiFactory _factory;

    public HangfireDashboardTests(ClaimsApiFactory factory)
    {
        _factory = factory;
    }

    #region Dashboard tests

    [Fact]
    public async Task Dashboard_NoToken_Returns401()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(Dashboard);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("handler")]
    [InlineData("supervisor")]
    public async Task Dashboard_NotManager_Returns403(string userName)
    {
        using var client = _factory.CreateClient();
        string token = await TokenAsync(userName);

        using var response = await client.GetAsync($"{Dashboard}?access_token={token}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // The token from the query string is kept in a cookie, so the dashboard's next requests need no query string.
    [Fact]
    public async Task Dashboard_ManagerTokenInQuery_OpensAndKeepsCookie()
    {
        using var client = _factory.CreateClient();
        string token = await TokenAsync("manager");

        using var first = await client.GetAsync($"{Dashboard}?access_token={token}");
        using var next = await client.GetAsync(Dashboard);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Contains(first.Headers.GetValues("Set-Cookie"), c => c.Contains("httponly", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);
    }

    #endregion

    private async Task<string> TokenAsync(string userName)
    {
        using var signedIn = await _factory.CreateClient().SignInAsAsync(userName);
        return signedIn.DefaultRequestHeaders.Authorization!.Parameter!;
    }
}
