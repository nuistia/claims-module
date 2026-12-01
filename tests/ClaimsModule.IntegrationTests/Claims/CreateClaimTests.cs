using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClaimsModule.IntegrationTests.Infrastructure;

namespace ClaimsModule.IntegrationTests.Claims;

[Collection(ApiTestGroup.Name)]
public class CreateClaimTests
{
    private readonly ClaimsApiFactory _factory;

    public CreateClaimTests(ClaimsApiFactory factory)
    {
        _factory = factory;
    }

    #region Create tests

    // Spec 10.1 and 5.2: 201 with the full claim, a CLM-{YYYY}-{0000000} number, Draft status, all child rows.
    [Fact]
    public async Task Create_CompleteFnol_Returns201WithDraftClaimAndNumber()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var policyId = await client.PolicyIdAsync(ClaimRequests.MeridianPolicyNumber);

        using var response = await client.PostAsJsonAsync("/api/claims", ClaimRequests.ValidBody(policyId));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var claim = await response.ReadJsonAsync();
        var id = claim.GetProperty("id").GetGuid();
        Assert.EndsWith($"/api/claims/{id}", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Matches(@"^CLM-\d{4}-\d{7}$", claim.GetProperty("claimNumber").GetString());
        Assert.StartsWith($"CLM-{DateTimeOffset.UtcNow.Year}-", claim.GetProperty("claimNumber").GetString(), StringComparison.Ordinal);
        Assert.Equal("Draft", claim.GetProperty("status").GetString());
        Assert.Equal("Critical", claim.GetProperty("severity").GetString());
        Assert.Equal(ClaimRequests.MeridianPolicyNumber, claim.GetProperty("policyNumber").GetString());
        Assert.Equal("Meridian Transport LLC", claim.GetProperty("clientName").GetString());
        Assert.Equal(2, claim.GetProperty("parties").GetArrayLength());
        Assert.Equal(1, claim.GetProperty("riskObjects").GetArrayLength());

        var lossEvent = claim.GetProperty("lossEvent");
        Assert.Equal("COL-VEH-COL", lossEvent.GetProperty("causeOfLossCode").GetString());
        Assert.Equal("Vehicle Collision", lossEvent.GetProperty("causeOfLossName").GetString());
        Assert.Equal(12500.50m, lossEvent.GetProperty("estimatedLossAmount").GetDecimal());
        Assert.Equal("USD", lossEvent.GetProperty("estimatedLossCurrency").GetString());

        // A complete FNOL raises nothing.
        Assert.Equal(0, claim.GetProperty("validationIssues").GetArrayLength());

        // The CLAIM_CREATED audit entry is written in the same transaction (spec 7.4).
        Assert.Contains(claim.GetProperty("recentAuditEntries").EnumerateArray(),
            entry => entry.GetProperty("eventType").GetString() == "CLAIM_CREATED");
    }

    // BR-C-04: each claim gets the next number; numbers are never reused.
    [Fact]
    public async Task Create_TwoClaims_GetConsecutiveNumbers()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var policyId = await client.PolicyIdAsync(ClaimRequests.MeridianPolicyNumber);

        var first = await client.CreateClaimAsync(ClaimRequests.ValidBody(policyId));
        var second = await client.CreateClaimAsync(ClaimRequests.ValidBody(policyId));

        Assert.Equal(Sequence(first) + 1, Sequence(second));
    }

    // BR-C-03 and BR-C-06 (spec 5.4): no claimant is Critical, no policy and no risk objects are Warnings;
    // the claim is still saved as Draft.
    [Fact]
    public async Task Create_NoPolicyNoClaimantNoRiskObjects_SavesDraftWithIssues()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var body = ClaimRequests.ValidBody(policyId: null);
        body["parties"] = Array.Empty<object>();
        body["riskObjects"] = Array.Empty<object>();

        var claim = await client.CreateClaimAsync(body);

        Assert.Equal("Draft", claim.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, claim.GetProperty("policyNumber").ValueKind);
        var issues = claim.GetProperty("validationIssues").EnumerateArray()
            .ToDictionary(i => i.GetProperty("code").GetString()!, i => i.GetProperty("severity").GetString());
        Assert.Equal(3, issues.Count);
        Assert.Equal("Critical", issues["NO_CLAIMANT"]);
        Assert.Equal("Warning", issues["NO_POLICY_LINKED"]);
        Assert.Equal("Warning", issues["NO_RISK_OBJECTS"]);
    }

    // BR-P-01 (spec 7.5): a loss date outside the policy period is a Warning, not a rejection.
    [Fact]
    public async Task Create_LossDateOutsidePolicyPeriod_SavesDraftWithWarning()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var body = ClaimRequests.ValidBody(await client.PolicyIdAsync(ClaimRequests.ArchivedPolicyNumber));

        var claim = await client.CreateClaimAsync(body);

        var issue = Assert.Single(claim.GetProperty("validationIssues").EnumerateArray());
        Assert.Equal("LOSS_DATE_OUTSIDE_POLICY_PERIOD", issue.GetProperty("code").GetString());
        Assert.Equal("Warning", issue.GetProperty("severity").GetString());
    }

    // Spec 8 and 10.4: broken field rules give 422 with messages keyed by field, and nothing is saved.
    [Theory]
    [InlineData("lossDescription", "Too short by one.12", "LossDescription")] // 19 characters, BR-C-07
    [InlineData("causeOfLossCode", "COL-NOPE", "CauseOfLossCode")] // BR-C-05
    [InlineData("estimatedLossAmount", "-0.01", "EstimatedLossAmount")]
    public async Task Create_InvalidField_Returns422AndSavesNothing(string field, string value, string errorKey)
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var body = ClaimRequests.ValidBody(await client.PolicyIdAsync(ClaimRequests.MeridianPolicyNumber));
        body[field] = field == "estimatedLossAmount" ? decimal.Parse(value, CultureInfo.InvariantCulture) : value;
        var countBefore = await TotalClaimsAsync(client);

        using var response = await client.PostAsJsonAsync("/api/claims", body);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.ReadJsonAsync();
        Assert.Equal("ValidationError", problem.GetProperty("type").GetString());
        Assert.True(problem.GetProperty("errors").TryGetProperty(errorKey, out _));
        Assert.Equal(countBefore, await TotalClaimsAsync(client));
    }

    // BR-C-01: the loss date can't be in the future (checked against the server clock).
    [Fact]
    public async Task Create_LossDateTomorrow_Returns422()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var body = ClaimRequests.ValidBody(policyId: null);
        body["lossDate"] = DateTimeOffset.UtcNow.AddDays(1);

        using var response = await client.PostAsJsonAsync("/api/claims", body);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        Assert.Equal("Loss date cannot be in the future.", errors.GetProperty("LossDate")[0].GetString());
    }

    // Spec 8 boundary values that must still be accepted.
    [Theory]
    [InlineData("description-exactly-20")]
    [InlineData("estimated-loss-zero")]
    [InlineData("estimated-loss-4-decimals")]
    [InlineData("location-at-max")]
    [InlineData("police-report-at-max")]
    [InlineData("no-optional-fields")]
    public async Task Create_FieldAtBoundary_Returns201(string caseName)
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var body = ClaimRequests.ValidBody(policyId: null);
        ApplyCase(body, caseName);

        using var response = await client.PostAsJsonAsync("/api/claims", body);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    // Spec 8 boundary values one step past the limit, and the party and risk object rules (spec 9.3, 9.4).
    [Theory]
    [InlineData("description-20-with-spaces", "LossDescription")]
    [InlineData("description-missing", "LossDescription")]
    [InlineData("loss-date-missing", "LossDate")]
    [InlineData("cause-missing", "CauseOfLossCode")]
    [InlineData("estimated-loss-5-decimals", "EstimatedLossAmount")]
    [InlineData("location-over-max", "LossLocation")]
    [InlineData("police-report-over-max", "PoliceReportNumber")]
    [InlineData("person-without-last-name", "Parties[1].LastName")]
    [InlineData("company-without-name", "Parties[0].CompanyName")]
    [InlineData("party-bad-email", "Parties[0].Email")]
    [InlineData("risk-object-without-description", "RiskObjects[0].AssetDescription")]
    [InlineData("two-primary-risk-objects", "RiskObjects")]
    public async Task Create_FieldPastBoundary_Returns422(string caseName, string errorKey)
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var body = ClaimRequests.ValidBody(policyId: null);
        ApplyCase(body, caseName);

        using var response = await client.PostAsJsonAsync("/api/claims", body);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        Assert.True(errors.TryGetProperty(errorKey, out _), $"No error for {errorKey}: {errors}");
    }

    // Severity is optional and defaults to Standard (spec 9.1).
    [Fact]
    public async Task Create_NoSeverity_DefaultsToStandard()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var body = ClaimRequests.ValidBody(policyId: null);
        body.Remove("severity");

        var claim = await client.CreateClaimAsync(body);

        Assert.Equal("Standard", claim.GetProperty("severity").GetString());
    }

    [Fact]
    public async Task Create_UnknownPolicy_Returns422()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");

        using var response = await client.PostAsJsonAsync("/api/claims", ClaimRequests.ValidBody(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("PolicyId", out _));
    }

    [Fact]
    public async Task Create_WithoutToken_Returns401()
    {
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/claims", ClaimRequests.ValidBody(null));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    #endregion

    #region Concurrency tests

    // BR-C-04: numbers are generated atomically. Parallel intakes each get their own number, and together they use
    // a run of consecutive numbers with no gap and no duplicate (the MERGE ... WITH (HOLDLOCK) counter).
    [Fact]
    public async Task Create_ParallelRequests_GetDistinctConsecutiveNumbers()
    {
        const int parallelRequests = 5;
        using var client = await _factory.CreateClient().SignInAsAsync("handler");

        var claims = await Task.WhenAll(Enumerable.Range(0, parallelRequests)
            .Select(_ => client.CreateClaimAsync(ClaimRequests.ValidBody(policyId: null))));

        var sequences = claims.Select(Sequence).Order().ToList();
        Assert.Equal(parallelRequests, sequences.Distinct().Count());
        Assert.Equal(parallelRequests - 1, sequences[^1] - sequences[0]);
    }

    #endregion

    private static void ApplyCase(Dictionary<string, object?> body, string caseName)
    {
        var parties = (Dictionary<string, object?>[])body["parties"]!;
        var riskObjects = (Dictionary<string, object?>[])body["riskObjects"]!;

        switch (caseName)
        {
            case "description-exactly-20": body["lossDescription"] = new string('d', 20); break;
            case "description-20-with-spaces": body["lossDescription"] = $"  {new string('d', 19)}  "; break;
            case "description-missing": body.Remove("lossDescription"); break;
            case "loss-date-missing": body.Remove("lossDate"); break;
            case "cause-missing": body.Remove("causeOfLossCode"); break;
            case "estimated-loss-zero": body["estimatedLossAmount"] = 0m; break;
            case "estimated-loss-4-decimals": body["estimatedLossAmount"] = 0.0001m; break;
            case "estimated-loss-5-decimals": body["estimatedLossAmount"] = 0.00001m; break;
            case "location-at-max": body["lossLocation"] = new string('l', 500); break;
            case "location-over-max": body["lossLocation"] = new string('l', 501); break;
            case "police-report-at-max": body["policeReportNumber"] = new string('p', 100); break;
            case "police-report-over-max": body["policeReportNumber"] = new string('p', 101); break;
            case "no-optional-fields":
                foreach (var key in new[] { "lossLocation", "estimatedLossAmount", "policeReportNumber", "severity" })
                {
                    body.Remove(key);
                }

                break;
            case "person-without-last-name": parties[1].Remove("lastName"); break;
            case "company-without-name": parties[0].Remove("companyName"); break;
            case "party-bad-email": parties[0]["email"] = "not-an-email"; break;
            case "risk-object-without-description": riskObjects[0]["assetDescription"] = ""; break;
            case "two-primary-risk-objects":
                body["riskObjects"] = new[] { riskObjects[0], new Dictionary<string, object?>(riskObjects[0]) };
                break;
            default: throw new ArgumentOutOfRangeException(nameof(caseName), caseName, "Unknown case.");
        }
    }

    private static int Sequence(JsonElement claim) =>
        int.Parse(claim.GetProperty("claimNumber").GetString()!.AsSpan(9), CultureInfo.InvariantCulture);

    private static async Task<int> TotalClaimsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/claims?pageSize=1")).GetProperty("totalCount").GetInt32();
}
