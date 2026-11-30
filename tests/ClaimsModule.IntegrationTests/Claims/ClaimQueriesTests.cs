using System.Net;
using System.Security.Claims;
using System.Net.Http.Json;
using System.Text.Json;
using ClaimsModule.IntegrationTests.Infrastructure;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using ClaimsModule.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ClaimsModule.IntegrationTests.Claims;

/// <summary>
/// The list and detail endpoints. The test database is shared by the whole run, so each test filters down to
/// the claims it created itself.
/// </summary>
[Collection(ApiTestGroup.Name)]
public class ClaimQueriesTests
{
    private readonly ClaimsApiFactory _factory;

    public ClaimQueriesTests(ClaimsApiFactory factory)
    {
        _factory = factory;
    }

    #region List tests

    // Spec 10.1: summary rows with id, claimNumber, clientName, policyNumber, lossDate, status, totalReserves.
    [Fact]
    public async Task List_SearchByFullClaimNumber_ReturnsSummaryRow()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var created = await client.CreateClaimAsync(ClaimRequests.ValidBody(await client.PolicyIdAsync(ClaimRequests.MeridianPolicyNumber)));
        var number = created.GetProperty("claimNumber").GetString();

        var page = await client.GetFromJsonAsync<JsonElement>($"/api/claims?search={number}");

        var row = Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.Equal(created.GetProperty("id").GetGuid(), row.GetProperty("id").GetGuid());
        Assert.Equal(number, row.GetProperty("claimNumber").GetString());
        Assert.Equal("Meridian Transport LLC", row.GetProperty("clientName").GetString());
        Assert.Equal(ClaimRequests.MeridianPolicyNumber, row.GetProperty("policyNumber").GetString());
        Assert.Equal(ClaimRequests.LossDateInMeridianPeriod, row.GetProperty("lossDate").GetDateTimeOffset());
        Assert.Equal("Draft", row.GetProperty("status").GetString());
        Assert.Equal("Vehicle Collision", row.GetProperty("causeOfLossName").GetString());
        Assert.Equal(0m, row.GetProperty("totalReserves").GetDecimal());
        Assert.False(row.GetProperty("isSlaBreached").GetBoolean());
        Assert.Equal(1, page.GetProperty("totalCount").GetInt32());
    }

    // Spec 10.1: search matches part of a claim number.
    [Fact]
    public async Task List_SearchByPartialClaimNumber_FindsClaim()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var created = await client.CreateClaimAsync(ClaimRequests.ValidBody(null));
        var number = created.GetProperty("claimNumber").GetString()!;

        var page = await client.GetFromJsonAsync<JsonElement>($"/api/claims?search={number[^7..]}&pageSize=100");

        Assert.Contains(page.GetProperty("items").EnumerateArray(), row => row.GetProperty("claimNumber").GetString() == number);
    }

    // Spec 10.1: search matches part of a client name; LIKE wildcards in the text are taken literally.
    [Theory]
    [InlineData("harborview", 1)]
    [InlineData("%", 0)]
    [InlineData("_", 0)]
    public async Task List_SearchByClientName_MatchesLiterally(string search, int expectedHarborviewRows)
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var harborview = await client.PolicyIdAsync("POL-2024-001002");
        await client.CreateClaimAsync(ClaimRequests.ValidBody(harborview));

        var page = await client.GetFromJsonAsync<JsonElement>(
            $"/api/claims?policyId={harborview}&search={Uri.EscapeDataString(search)}&pageSize=1");

        Assert.Equal(expectedHarborviewRows, Math.Min(1, page.GetProperty("totalCount").GetInt32()));
    }

    // Spec 11.1: status is a multi-select; filters combine with AND.
    [Fact]
    public async Task List_StatusAndCauseFilters_CombineWithAnd()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var body = ClaimRequests.ValidBody(null);
        body["causeOfLossCode"] = "COL-EQUIP";
        await client.CreateClaimAsync(body);

        var draft = await client.GetFromJsonAsync<JsonElement>("/api/claims?status=Draft&status=Open&causeOfLossCode=COL-EQUIP&pageSize=100");
        var closed = await client.GetFromJsonAsync<JsonElement>("/api/claims?status=Closed&causeOfLossCode=COL-EQUIP");

        Assert.NotEmpty(draft.GetProperty("items").EnumerateArray());
        Assert.All(draft.GetProperty("items").EnumerateArray(), row =>
        {
            Assert.Equal("COL-EQUIP", row.GetProperty("causeOfLossCode").GetString());
            Assert.Contains(row.GetProperty("status").GetString(), new[] { "Draft", "Open" });
        });
        Assert.Equal(0, closed.GetProperty("totalCount").GetInt32());
    }

    // Loss date range: both ends inclusive, by UTC day (boundary values on each side).
    [Theory]
    [InlineData("2025-06-15", "2025-06-15", true)]
    [InlineData("2025-06-16", null, false)]
    [InlineData(null, "2025-06-14", false)]
    [InlineData("2025-06-14", "2025-06-16", true)]
    public async Task List_LossDateRange_IsInclusiveByDay(string? from, string? to, bool expectFound)
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var created = await client.CreateClaimAsync(ClaimRequests.ValidBody(null));
        var number = created.GetProperty("claimNumber").GetString();
        var query = $"/api/claims?search={number}" + (from is null ? "" : $"&dateFrom={from}") + (to is null ? "" : $"&dateTo={to}");

        var page = await client.GetFromJsonAsync<JsonElement>(query);

        Assert.Equal(expectFound ? 1 : 0, page.GetProperty("totalCount").GetInt32());
    }

    // Paging: page size boundaries (1 and 100 accepted, 0 and 101 rejected), and dateTo before dateFrom.
    [Theory]
    [InlineData("pageSize=1", HttpStatusCode.OK)]
    [InlineData("pageSize=100", HttpStatusCode.OK)]
    [InlineData("pageSize=0", HttpStatusCode.UnprocessableEntity)]
    [InlineData("pageSize=101", HttpStatusCode.UnprocessableEntity)]
    [InlineData("page=0", HttpStatusCode.UnprocessableEntity)]
    [InlineData("dateFrom=2025-06-02&dateTo=2025-06-01", HttpStatusCode.UnprocessableEntity)]
    public async Task List_PagingAndRangeLimits(string query, HttpStatusCode expected)
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");

        using var response = await client.GetAsync($"/api/claims?{query}");

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task List_PageSizeOne_ReturnsOneRowAndTotals()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        await client.CreateClaimAsync(ClaimRequests.ValidBody(null));
        await client.CreateClaimAsync(ClaimRequests.ValidBody(null));

        var page = await client.GetFromJsonAsync<JsonElement>("/api/claims?page=2&pageSize=1");

        Assert.Equal(1, page.GetProperty("items").GetArrayLength());
        Assert.Equal(2, page.GetProperty("page").GetInt32());
        Assert.Equal(page.GetProperty("totalCount").GetInt32(), page.GetProperty("totalPages").GetInt32());
    }

    // Spec 12.2 and decisions.md D4: "SLA breached" is derived from UpdatedAt, never stored. Draft claims older
    // than 48 hours are breached (the exact 48-hour boundary is covered by the domain tests).
    [Theory]
    [InlineData(47, false)]
    [InlineData(49, true)]
    public async Task List_DraftNotUpdatedFor_ShowsSlaBreach(int hoursAgo, bool expectedBreached)
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var created = await client.CreateClaimAsync(ClaimRequests.ValidBody(null));
        await SetUpdatedAtAsync(created.GetProperty("id").GetGuid(), DateTimeOffset.UtcNow.AddHours(-hoursAgo));

        var page = await client.GetFromJsonAsync<JsonElement>($"/api/claims?search={created.GetProperty("claimNumber").GetString()}");
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/claims/{created.GetProperty("id").GetGuid()}");

        Assert.Equal(expectedBreached, page.GetProperty("items")[0].GetProperty("isSlaBreached").GetBoolean());
        Assert.Equal(expectedBreached, detail.GetProperty("isSlaBreached").GetBoolean());
    }

    // Total reserves = current balances of all components except SubrogationRecoverable (decisions.md A23).
    // The reserve workflow isn't exposed yet, so the balances are set directly in the database.
    [Fact]
    public async Task ListAndDetail_TotalReserves_ExcludeSubrogation()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var created = await client.CreateClaimAsync(ClaimRequests.ValidBody(null));
        var claimId = created.GetProperty("id").GetGuid();
        await AddReserveAsync(client, claimId, ReserveComponentType.Indemnity, 1000m);
        await AddReserveAsync(client, claimId, ReserveComponentType.Expense, 250.5m);
        await AddReserveAsync(client, claimId, ReserveComponentType.SubrogationRecoverable, -400m);

        var page = await client.GetFromJsonAsync<JsonElement>($"/api/claims?search={created.GetProperty("claimNumber").GetString()}");
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/claims/{claimId}");

        Assert.Equal(1250.5m, page.GetProperty("items")[0].GetProperty("totalReserves").GetDecimal());
        Assert.Equal(1250.5m, detail.GetProperty("totalReserves").GetDecimal());
        Assert.Equal(
            ["Indemnity", "Expense", "SubrogationRecoverable"],
            detail.GetProperty("reserves").EnumerateArray().Select(r => r.GetProperty("componentType").GetString()!).ToArray());
        Assert.All(detail.GetProperty("reserves").EnumerateArray(), r => Assert.Equal(0m, r.GetProperty("pendingAmount").GetDecimal()));
    }

    #endregion

    #region GetById tests

    [Fact]
    public async Task GetById_ExistingClaim_ReturnsDetail()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");
        var created = await client.CreateClaimAsync(ClaimRequests.ValidBody(null));
        var id = created.GetProperty("id").GetGuid();

        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/claims/{id}");

        Assert.Equal(created.GetProperty("claimNumber").GetString(), detail.GetProperty("claimNumber").GetString());
        var claimant = detail.GetProperty("parties").EnumerateArray().First();
        Assert.Equal("Claimant", claimant.GetProperty("partyRole").GetString());
        Assert.Equal("claims@meridian.test", claimant.GetProperty("contactEmail").GetString());
        Assert.True(detail.GetProperty("riskObjects")[0].GetProperty("isPrimary").GetBoolean());
        Assert.Equal(0, detail.GetProperty("reserves").GetArrayLength());
        Assert.Equal(0, detail.GetProperty("documents").GetArrayLength());
    }

    [Fact]
    public async Task GetById_UnknownClaim_Returns404()
    {
        using var client = await _factory.CreateClient().SignInAsAsync("handler");

        using var response = await client.GetAsync($"/api/claims/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    /// <summary>Ages a claim directly in the database; the API has no way to set UpdatedAt.</summary>
    private async Task SetUpdatedAtAsync(Guid claimId, DateTimeOffset updatedAt)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE Claims SET UpdatedAt = {updatedAt} WHERE ClaimId = {claimId}");
    }

    private async Task AddReserveAsync(HttpClient client, Guid claimId, ReserveComponentType type, decimal currentAmount)
    {
        await using var scope = _factory.Services.CreateAsyncScope();

        // New rows are stamped with the signed-in user's tenant, so the scope acts as the client's user.
        var token = new JsonWebToken(client.DefaultRequestHeaders.Authorization!.Parameter);
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(token.Claims, "Test")),
        };

        var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
        var component = ReserveComponent.Create(claimId, type);
        db.ReserveComponents.Add(component);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE ClaimReserveComponents SET CurrentAmount = {currentAmount} WHERE ReserveComponentId = {component.Id}");
    }
}
