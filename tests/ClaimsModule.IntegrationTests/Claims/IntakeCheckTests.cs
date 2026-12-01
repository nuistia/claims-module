using System.Net;
using System.Net.Http.Json;
using ClaimsModule.IntegrationTests.Infrastructure;

namespace ClaimsModule.IntegrationTests.Claims;

/// <summary>The no-save intake check before Create Claim (decisions.md F2).</summary>
[Collection(ApiTestGroup.Name)]
public class IntakeCheckTests
{
    private const string Url = "/api/claims/intake-check";

    private readonly ClaimsApiFactory _factory;

    public IntakeCheckTests(ClaimsApiFactory factory)
    {
        _factory = factory;
    }

    #region CheckIntake tests

    // A complete FNOL would get no issues.
    [Fact]
    public async Task CheckIntake_CompleteFnol_ReturnsNoIssues()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var body = ClaimRequests.ValidBody(await client.PolicyIdAsync(ClaimRequests.MeridianPolicyNumber));

        using var response = await client.PostAsJsonAsync(Url, body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, (await response.ReadJsonAsync()).GetArrayLength());
    }

    // Spec 5.4: the same findings Create Claim would record, and nothing is saved.
    [Fact]
    public async Task CheckIntake_NoPolicyNoClaimantNoRiskObjects_ReturnsThreeIssuesAndSavesNothing()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var body = ClaimRequests.ValidBody(policyId: null);
        body["parties"] = Array.Empty<object>();
        body["riskObjects"] = Array.Empty<object>();
        var countBefore = await TotalClaimsAsync(client);

        using var response = await client.PostAsJsonAsync(Url, body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var issues = (await response.ReadJsonAsync()).EnumerateArray()
            .ToDictionary(i => i.GetProperty("code").GetString()!, i => i.GetProperty("severity").GetString());
        Assert.Equal(3, issues.Count);
        Assert.Equal("Critical", issues["NO_CLAIMANT"]);
        Assert.Equal("Warning", issues["NO_POLICY_LINKED"]);
        Assert.Equal("Warning", issues["NO_RISK_OBJECTS"]);
        Assert.Equal(countBefore, await TotalClaimsAsync(client));
    }

    // BR-P-01: a loss date outside the policy period is a Warning.
    [Fact]
    public async Task CheckIntake_LossDateOutsidePolicyPeriod_ReturnsWarning()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var body = ClaimRequests.ValidBody(await client.PolicyIdAsync(ClaimRequests.ArchivedPolicyNumber));

        using var response = await client.PostAsJsonAsync(Url, body);

        var issue = Assert.Single((await response.ReadJsonAsync()).EnumerateArray());
        Assert.Equal("LOSS_DATE_OUTSIDE_POLICY_PERIOD", issue.GetProperty("code").GetString());
        Assert.Equal("Warning", issue.GetProperty("severity").GetString());
    }

    // Spec 10.4: a missing loss date or an unknown policy gives 422 keyed by field.
    [Theory]
    [InlineData("lossDate", "LossDate")]
    [InlineData("policyId", "PolicyId")]
    public async Task CheckIntake_MissingLossDateOrUnknownPolicy_Returns422(string field, string errorKey)
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var body = ClaimRequests.ValidBody(await client.PolicyIdAsync(ClaimRequests.MeridianPolicyNumber));
        body[field] = field == "policyId" ? Guid.NewGuid() : null;

        using var response = await client.PostAsJsonAsync(Url, body);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty(errorKey, out _));
    }

    // Like every endpoint, it needs a signed-in user.
    [Fact]
    public async Task CheckIntake_WithoutToken_Returns401()
    {
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync(Url, ClaimRequests.ValidBody(policyId: null));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    #endregion

    private static async Task<int> TotalClaimsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/claims?pageSize=1")).GetProperty("totalCount").GetInt32();
}
