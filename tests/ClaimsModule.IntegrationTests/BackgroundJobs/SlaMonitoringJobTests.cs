using System.Net.Http.Json;
using System.Text.Json;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Infrastructure.BackgroundJobs;
using ClaimsModule.IntegrationTests.Claims;
using ClaimsModule.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.IntegrationTests.BackgroundJobs;

/// <summary>
/// <c>SlaMonitoringJob</c> (spec 12.2): Draft and Open claims not updated for 48 hours get one
/// <c>SLA_BREACH_DETECTED</c> entry per 24 hours, and the claim is not changed (decisions.md B2). Times are set
/// one minute either side of each limit, because the job reads the real clock.
/// </summary>
[Collection(ApiTestGroup.Name)]
public class SlaMonitoringJobTests
{
    private const string BreachDescription = "Claim has not been updated in 48 hours";

    private static readonly TimeSpan Margin = TimeSpan.FromMinutes(1);

    private readonly ClaimsApiFactory _factory;

    public SlaMonitoringJobTests(ClaimsApiFactory factory)
    {
        _factory = factory;
    }

    #region ExecuteAsync tests

    // Spec 12.2: a Draft claim just over 48 hours old gets one entry; status and UpdatedAt stay as they were.
    [Fact]
    public async Task ExecuteAsync_DraftNotUpdatedFor48Hours_WritesOneEntryAndLeavesClaim()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimAsync(handler);
        var lastUpdate = DateTimeOffset.UtcNow - ClaimSla.BreachAfter - Margin;
        await SetLastUpdateAsync(claimId, lastUpdate);

        await RunJobAsync();

        var entry = Assert.Single(await _factory.AuditEntriesAsync(claimId, AuditEventTypes.SlaBreachDetected));
        Assert.Equal(BreachDescription, entry.Description);
        Assert.Null(entry.CreatedByUserId);
        Assert.NotNull(entry.CorrelationId);
        var detail = await handler.GetFromJsonAsync<JsonElement>($"/api/claims/{claimId}");
        Assert.Equal("Draft", detail.GetProperty("status").GetString());
        Assert.Equal(lastUpdate, detail.GetProperty("lastUpdatedAt").GetDateTimeOffset(), TimeSpan.FromMilliseconds(1));
        Assert.True(detail.GetProperty("isSlaBreached").GetBoolean());
    }

    // Boundary: just under 48 hours is not a breach.
    [Fact]
    public async Task ExecuteAsync_UpdatedJustUnder48HoursAgo_WritesNothing()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimAsync(handler);
        await SetLastUpdateAsync(claimId, DateTimeOffset.UtcNow - ClaimSla.BreachAfter + Margin);

        await RunJobAsync();

        Assert.Empty(await _factory.AuditEntriesAsync(claimId, AuditEventTypes.SlaBreachDetected));
    }

    // Spec 12.2 idempotency: the next runs within 24 hours add nothing.
    [Fact]
    public async Task ExecuteAsync_RunAgain_WritesNoDuplicate()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimAsync(handler);
        await SetLastUpdateAsync(claimId, DateTimeOffset.UtcNow - ClaimSla.BreachAfter - Margin);

        await RunJobAsync();
        await RunJobAsync();

        Assert.Single(await _factory.AuditEntriesAsync(claimId, AuditEventTypes.SlaBreachDetected));
    }

    // Boundary of the 24-hour rule: a last entry just over 24 hours old allows a new one; just under does not.
    [Theory]
    [InlineData(1, 2)]
    [InlineData(-1, 1)]
    public async Task ExecuteAsync_LastEntryAroundTwentyFourHours_FollowsInterval(int minutesPastInterval, int expectedEntries)
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimAsync(handler);
        var now = DateTimeOffset.UtcNow;
        await SetLastUpdateAsync(claimId, now - ClaimSla.BreachAfter - ClaimSla.BreachAfter);
        await AddEarlierBreachEntryAsync(claimId, now - ClaimSla.BreachEntryInterval - TimeSpan.FromMinutes(minutesPastInterval));

        await RunJobAsync();

        Assert.Equal(expectedEntries, (await _factory.AuditEntriesAsync(claimId, AuditEventTypes.SlaBreachDetected)).Count);
    }

    // Spec 12.2: only Draft and Open are watched.
    [Theory]
    [InlineData("Open", 1)]
    [InlineData("UnderInvestigation", 0)]
    [InlineData("PendingPayment", 0)]
    [InlineData("Closed", 0)]
    [InlineData("Withdrawn", 0)]
    public async Task ExecuteAsync_Status_OnlyDraftAndOpenWatched(string status, int expectedEntries)
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimAsync(handler);
        await _factory.ExecuteSqlAsync($"UPDATE Claims SET Status = {status} WHERE ClaimId = {claimId}");
        await SetLastUpdateAsync(claimId, DateTimeOffset.UtcNow - ClaimSla.BreachAfter - Margin);

        await RunJobAsync();

        Assert.Equal(expectedEntries, (await _factory.AuditEntriesAsync(claimId, AuditEventTypes.SlaBreachDetected)).Count);
    }

    #endregion

    private Task<HttpClient> SignInAsync(string userName) => _factory.CreateClient().SignInAsAsync(userName);

    private static async Task<Guid> CreateClaimAsync(HttpClient client)
    {
        var body = ClaimRequests.ValidBody(await client.PolicyIdAsync(ClaimRequests.MeridianPolicyNumber));
        return (await client.CreateClaimAsync(body)).GetProperty("id").GetGuid();
    }

    private Task<int> SetLastUpdateAsync(Guid claimId, DateTimeOffset updatedAt) =>
        _factory.ExecuteSqlAsync($"UPDATE Claims SET UpdatedAt = {updatedAt} WHERE ClaimId = {claimId}");

    /// <summary>An earlier breach entry; the audit log allows inserts only, so it is inserted with its time.</summary>
    private Task<int> AddEarlierBreachEntryAsync(Guid claimId, DateTimeOffset createdAt) =>
        _factory.ExecuteSqlAsync($"""
            INSERT INTO ClaimAuditLog (ClaimId, EventType, Description, CreatedAt, UpdatedAt, OrganizationEntityId)
            SELECT ClaimId, {AuditEventTypes.SlaBreachDetected}, {BreachDescription}, {createdAt}, {createdAt}, OrganizationEntityId
            FROM Claims WHERE ClaimId = {claimId}
            """);

    private Task<int> RunJobAsync() =>
        _factory.RunInScopeAsync(services => services.GetRequiredService<SlaMonitoringJob>().ExecuteAsync(default));
}
