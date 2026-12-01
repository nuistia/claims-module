using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClaimsModule.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace ClaimsModule.IntegrationTests.ReferenceData;

[Collection(ApiTestGroup.Name)]
public class ReferenceDataEndpointsTests
{
    private readonly ClaimsApiFactory _factory;

    public ReferenceDataEndpointsTests(ClaimsApiFactory factory)
    {
        _factory = factory;
    }

    #region GetCauseOfLossCodes tests

    // Spec 5.6: all ten seeded codes, in the spec's order.
    [Fact]
    public async Task GetCauseOfLossCodes_NoFilter_ReturnsAllTenInSpecOrder()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");

        var codes = await client.GetFromJsonAsync<JsonElement>("/api/reference/cause-of-loss-codes");

        Assert.Equal(
            ["COL-FIRE", "COL-FLOOD", "COL-THEFT", "COL-VEH-COL", "COL-VEH-COMP", "COL-LIAB", "COL-EQUIP", "COL-WIND", "COL-INJURY", "COL-OTHER"],
            codes.EnumerateArray().Select(c => c.GetProperty("code").GetString()!).ToArray());
    }

    // Spec 10.3: optional peril category filter.
    [Theory]
    [InlineData("Weather", new[] { "COL-FLOOD", "COL-WIND" })]
    [InlineData("Auto", new[] { "COL-VEH-COL", "COL-VEH-COMP" })]
    [InlineData("General", new[] { "COL-OTHER" })]
    public async Task GetCauseOfLossCodes_ByPerilCategory_ReturnsThatCategory(string category, string[] expected)
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");

        var codes = await client.GetFromJsonAsync<JsonElement>($"/api/reference/cause-of-loss-codes?perilCategory={category}");

        Assert.Equal(expected, codes.EnumerateArray().Select(c => c.GetProperty("code").GetString()!).ToArray());
    }

    #endregion

    #region GetClaimStatuses tests

    // Spec 4.2 and 10.3: every status with its valid next statuses.
    [Fact]
    public async Task GetClaimStatuses_ReturnsEveryStatusWithNextStatuses()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");

        var statuses = (await client.GetFromJsonAsync<JsonElement>("/api/reference/claim-statuses"))
            .EnumerateArray()
            .ToDictionary(
                s => s.GetProperty("status").GetString()!,
                s => s.GetProperty("nextStatuses").EnumerateArray()
                    .ToDictionary(n => n.GetProperty("status").GetString()!, n => n.GetProperty("requiredRole").GetString()));

        // The full spec 4.2 table: 12 transitions; only reopening needs a supervisor.
        Assert.Equal(7, statuses.Count);
        Assert.Equal(["Open"], statuses["Draft"].Keys.ToArray());
        Assert.Equal(["UnderInvestigation", "PendingPayment", "Closed", "Withdrawn"], statuses["Open"].Keys.ToArray());
        Assert.Equal(["Open", "PendingPayment", "Closed", "Withdrawn"], statuses["UnderInvestigation"].Keys.ToArray());
        Assert.Equal(["Closed"], statuses["PendingPayment"].Keys.ToArray());
        Assert.Equal(["Reopened"], statuses["Closed"].Keys.ToArray());
        Assert.Equal(["Open"], statuses["Reopened"].Keys.ToArray());
        Assert.Empty(statuses["Withdrawn"]);
        Assert.Equal("Supervisor", statuses["Closed"]["Reopened"]);
        Assert.All(statuses.Where(s => s.Key != "Closed").SelectMany(s => s.Value.Values), role => Assert.Equal("Handler", role));
    }

    #endregion

    #region GetReserveAuthority tests

    // Spec 6.3 and BR-R-05: the spec's limits when the ReserveAuthority section is left out.
    [Fact]
    public async Task GetReserveAuthority_DefaultOptions_ReturnsSpecLimits()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");

        var limits = await client.GetFromJsonAsync<JsonElement>("/api/reference/reserve-authority");

        Assert.Equal(10_000m, limits.GetProperty("autoApprovalLimit").GetDecimal());
        Assert.Equal(100_000m, limits.GetProperty("supervisorLimit").GetDecimal());
        Assert.Equal(10_000_000m, limits.GetProperty("claimTotalLimit").GetDecimal());
        Assert.Equal("USD", limits.GetProperty("currency").GetString());
    }

    // The endpoint reads the same options the reserve handlers use, so a configured limit shows up here too.
    [Fact]
    public async Task GetReserveAuthority_ConfiguredLimits_ReturnsThem()
    {
        JsonElement limits;
        using (var factory = _factory.WithWebHostBuilder(builder => builder
            .UseSetting("ReserveAuthority:AutoApprovalLimit", "500")
            .UseSetting("ReserveAuthority:SupervisorLimit", "5000")))
        {
            using var client = await factory.CreateClient().SignInAsAsync("handler");
            limits = (await client.GetFromJsonAsync<JsonElement>("/api/reference/reserve-authority")).Clone();
        }

        _factory.RestoreHangfireGlobals();

        Assert.Equal(500m, limits.GetProperty("autoApprovalLimit").GetDecimal());
        Assert.Equal(5_000m, limits.GetProperty("supervisorLimit").GetDecimal());
        Assert.Equal(10_000_000m, limits.GetProperty("claimTotalLimit").GetDecimal());
    }

    [Fact]
    public async Task GetReserveAuthority_Anonymous_Returns401()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/api/reference/reserve-authority");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    #endregion

    #region Policies tests

    // Spec 10.3: search by part of a policy number or client name, with dates, status and coverage types.
    [Theory]
    [InlineData("001001", "POL-2024-001001")]
    [InlineData("stanton", "POL-2025-002002")]
    [InlineData("Archived", "POL-2023-000099")]
    public async Task SearchPolicies_ByNumberOrClient_ReturnsMatch(string q, string expectedNumber)
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");

        var policies = await client.GetFromJsonAsync<JsonElement>($"/api/policies/search?q={q}");

        var policy = Assert.Single(policies.EnumerateArray());
        Assert.Equal(expectedNumber, policy.GetProperty("policyNumber").GetString());
    }

    [Fact]
    public async Task SearchPolicies_NoTerm_ReturnsAllFiveSeededPolicies()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");

        var policies = await client.GetFromJsonAsync<JsonElement>("/api/policies/search");

        Assert.Equal(5, policies.GetArrayLength());
    }

    // Spec 5.5: the Meridian row as seeded.
    [Fact]
    public async Task GetCoverage_Meridian_ReturnsPeriodAndCoverageTypes()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var id = (await client.GetFromJsonAsync<JsonElement>("/api/policies/search?q=POL-2024-001001"))[0].GetProperty("id").GetGuid();

        var policy = await client.GetFromJsonAsync<JsonElement>($"/api/policies/{id}/coverage");

        Assert.Equal("2024-01-01", policy.GetProperty("effectiveDate").GetString());
        Assert.Equal("2026-12-31", policy.GetProperty("expirationDate").GetString());
        Assert.Equal("Active", policy.GetProperty("status").GetString());
        Assert.Equal(["Vehicle", "Cargo"], policy.GetProperty("coverageTypes").EnumerateArray().Select(c => c.GetString()!).ToArray());
    }

    [Fact]
    public async Task GetCoverage_UnknownPolicy_Returns404()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");

        using var response = await client.GetAsync($"/api/policies/{Guid.NewGuid()}/coverage");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion
}
