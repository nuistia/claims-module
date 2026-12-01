using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClaimsModule.Domain.Reserves.Enums;
using ClaimsModule.IntegrationTests.Infrastructure;

namespace ClaimsModule.IntegrationTests.Claims;

/// <summary>
/// <c>PUT /api/claims/{id}/status</c>: the state machine (spec 4.2), its conditions (spec 4.3), the roles from the
/// <c>ClaimStatusTransitions</c> table, the audit entries and the edit lock on Closed and Withdrawn claims.
/// </summary>
[Collection(ApiTestGroup.Name)]
public class ClaimStatusTests
{
    private readonly ClaimsApiFactory _factory;

    public ClaimStatusTests(ClaimsApiFactory factory)
    {
        _factory = factory;
    }

    #region ChangeStatus tests

    // BR-ST-02: a complete Draft claim opens; the user who opens it becomes its handler; STATUS_CHANGED is audited.
    [Fact]
    public async Task ChangeStatus_DraftToOpen_Returns204AssignsHandlerAndAudits()
    {
        using var client = await SignInAsync("handler");
        var claimId = await CreateClaimAsync(client);

        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "Open" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var detail = await DetailAsync(client, claimId);
        Assert.Equal("Open", detail.GetProperty("status").GetString());
        Assert.Equal("Claims Handler", detail.GetProperty("assignedHandlerName").GetString());
        Assert.Contains(AuditTypes(detail), t => t == "STATUS_CHANGED");
    }

    // BR-ST-01: a move not in the table gives 422 listing the valid next statuses, keyed by TargetStatus.
    [Fact]
    public async Task ChangeStatus_MoveNotAllowed_Returns422WithValidNextStatuses()
    {
        using var client = await SignInAsync("handler");
        var claimId = await CreateClaimAsync(client);

        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "Closed" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(
            "Transition from Draft to Closed is not permitted. Valid next statuses: Open.",
            ErrorMessages(await response.ReadJsonAsync(), "TargetStatus").Single());
    }

    // BR-ST-02: without a Claimant the claim has the Critical "no claimant" issue; both conditions are listed.
    [Fact]
    public async Task ChangeStatus_DraftToOpenWithoutClaimant_Returns422ListingEveryCondition()
    {
        using var client = await SignInAsync("handler");
        var claimId = await CreateClaimAsync(client, withParties: false);

        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "Open" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("Claim.Status.OpenCriticalIssues", out _));
        Assert.True(errors.TryGetProperty("Claim.Status.ClaimantRequired", out _));
    }

    // BR-C-02 (decisions.md B15): the loss-date warning must be acknowledged first; after that the claim opens.
    [Fact]
    public async Task ChangeStatus_DraftToOpenWithLossDateWarning_Returns422UntilAcknowledged()
    {
        using var client = await SignInAsync("handler");
        var claimId = await CreateClaimAsync(client, policyNumber: ClaimRequests.ArchivedPolicyNumber);

        using var refused = await PutStatusAsync(client, claimId, new { targetStatus = "Open" });
        var issueId = IssueId(await DetailAsync(client, claimId), "LOSS_DATE_OUTSIDE_POLICY_PERIOD");
        using var acknowledged = await client.PostAsync($"/api/claims/{claimId}/validation-issues/{issueId}/acknowledge", null);
        using var opened = await PutStatusAsync(client, claimId, new { targetStatus = "Open" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.True((await refused.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Claim.Status.LossDateWarningOpen", out _));
        Assert.Equal(HttpStatusCode.NoContent, acknowledged.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, opened.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_MissingTargetStatus_Returns422()
    {
        using var client = await SignInAsync("handler");
        var claimId = await CreateClaimAsync(client);

        using var response = await PutStatusAsync(client, claimId, new { reason = "No target." });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.NotEmpty(ErrorMessages(await response.ReadJsonAsync(), "TargetStatus"));
    }

    // A status name that doesn't exist can't be read from the body: 400, like any unreadable request.
    [Fact]
    public async Task ChangeStatus_UnknownStatusName_Returns400()
    {
        using var client = await SignInAsync("handler");
        var claimId = await CreateClaimAsync(client);

        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "Archived" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_UnknownClaim_Returns404()
    {
        using var client = await SignInAsync("handler");

        using var response = await PutStatusAsync(client, Guid.NewGuid(), new { targetStatus = "Open" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    #region ChangeStatus to PendingPayment tests

    // Spec 4.2: PendingPayment needs an approved reserve; a pending one isn't enough.
    [Fact]
    public async Task ChangeStatus_ToPendingPaymentWithOnlyPendingReserve_Returns422()
    {
        using var client = await SignInAsync("handler");
        var claimId = await OpenClaimAsync(client);
        await AddTransactionAsync(client, claimId, ApprovalStatus.PendingApproval);

        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "PendingPayment" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Claim.Status.ApprovedReserveRequired", out _));
    }

    // An auto-approved transaction counts as approved (decisions.md B16).
    [Theory]
    [InlineData(ApprovalStatus.Approved)]
    [InlineData(ApprovalStatus.AutoApproved)]
    public async Task ChangeStatus_ToPendingPaymentWithApprovedReserve_Returns204(ApprovalStatus approvalStatus)
    {
        using var client = await SignInAsync("handler");
        var claimId = await OpenClaimAsync(client);
        await AddTransactionAsync(client, claimId, approvalStatus);

        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "PendingPayment" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    #endregion

    #region ChangeStatus to Closed tests

    // Spec 4.3: an Open claim with no reserves closes; CLAIM_CLOSED is audited next to STATUS_CHANGED (spec 14.1).
    [Fact]
    public async Task ChangeStatus_CloseOpenClaim_Returns204SetsClosedAtAndAudits()
    {
        using var client = await SignInAsync("handler");
        var claimId = await OpenClaimAsync(client);

        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "Closed", reason = "Settled in full." });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var detail = await DetailAsync(client, claimId);
        Assert.Equal("Closed", detail.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.String, detail.GetProperty("closedAt").ValueKind);
        Assert.Equal("Settled in full.", detail.GetProperty("closureReason").GetString());
        Assert.Contains(AuditTypes(detail), t => t == "CLAIM_CLOSED");
    }

    // CC-01: a reserve transaction pending approval blocks closing.
    [Fact]
    public async Task ChangeStatus_CloseWithPendingReserve_Returns422Cc01()
    {
        using var client = await SignInAsync("handler");
        var claimId = await OpenClaimAsync(client);
        await AddTransactionAsync(client, claimId, ApprovalStatus.PendingApproval);

        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "Closed" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Claim.Close.PendingReserves", out _));
    }

    // CC-04: a reserve balance blocks closing until the user confirms it and gives a justification note.
    [Fact]
    public async Task ChangeStatus_CloseWithOpenBalance_Returns422UntilConfirmedWithReason()
    {
        using var client = await SignInAsync("handler");
        var claimId = await OpenClaimAsync(client);
        await _factory.AddReserveComponentAsync(client, claimId, ReserveComponentType.Indemnity, 0.01m);

        using var unconfirmed = await PutStatusAsync(client, claimId, new { targetStatus = "Closed", reason = "Settled." });
        using var confirmed = await PutStatusAsync(
            client, claimId, new { targetStatus = "Closed", reason = "Remaining reserve released next month.", confirmOpenReserves = true });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, unconfirmed.StatusCode);
        Assert.True((await unconfirmed.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Claim.Close.OpenReservesNotConfirmed", out _));
        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
    }

    // CC-04 boundary: a zero balance, or a negative subrogation recovery, is not an open reserve.
    [Theory]
    [InlineData(ReserveComponentType.Indemnity, 0)]
    [InlineData(ReserveComponentType.SubrogationRecoverable, -250)]
    public async Task ChangeStatus_CloseWithNoPositiveBalance_Returns204WithoutConfirmation(ReserveComponentType type, decimal amount)
    {
        using var client = await SignInAsync("handler");
        var claimId = await OpenClaimAsync(client);
        await _factory.AddReserveComponentAsync(client, claimId, type, amount);

        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "Closed" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    #endregion

    #region ChangeStatus to Withdrawn tests

    [Fact]
    public async Task ChangeStatus_WithdrawWithoutReason_Returns422OnReason()
    {
        using var client = await SignInAsync("handler");
        var claimId = await OpenClaimAsync(client);

        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "Withdrawn" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.NotEmpty(ErrorMessages(await response.ReadJsonAsync(), "Reason"));
    }

    [Fact]
    public async Task ChangeStatus_WithdrawWithReason_Returns204AndStoresReason()
    {
        using var client = await SignInAsync("handler");
        var claimId = await OpenClaimAsync(client);

        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "Withdrawn", reason = "Claimant withdrew in writing." });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var detail = await DetailAsync(client, claimId);
        Assert.Equal("Withdrawn", detail.GetProperty("status").GetString());
        Assert.Equal("Claimant withdrew in writing.", detail.GetProperty("closureReason").GetString());
    }

    #endregion

    #region ChangeStatus to Reopened tests

    // BR-ST-04 and the seeded RequiredRole (decisions.md B7): a Handler can't reopen.
    [Fact]
    public async Task ChangeStatus_ReopenAsHandler_Returns403()
    {
        using var client = await SignInAsync("handler");
        var claimId = await ClosedClaimAsync(client);

        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "Reopened", reason = "New evidence." });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Closed", (await DetailAsync(client, claimId)).GetProperty("status").GetString());
    }

    // BR-ST-04: a Supervisor, or a Manager (who inherits Supervisor rights), reopens straight to Open; audited.
    [Theory]
    [InlineData("supervisor")]
    [InlineData("manager")]
    public async Task ChangeStatus_ReopenAsSupervisorOrManager_Returns204EndsInOpenAndAudits(string userName)
    {
        using var handler = await SignInAsync("handler");
        var claimId = await ClosedClaimAsync(handler);
        using var client = await SignInAsync(userName);

        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "Reopened", reason = "New evidence." });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var detail = await DetailAsync(client, claimId);
        Assert.Equal("Open", detail.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("closedAt").ValueKind);
        Assert.Contains(AuditTypes(detail), t => t == "CLAIM_REOPENED");
    }

    [Fact]
    public async Task ChangeStatus_ReopenWithoutReason_Returns422OnReason()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await ClosedClaimAsync(handler);
        using var client = await SignInAsync("supervisor");

        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "Reopened" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.NotEmpty(ErrorMessages(await response.ReadJsonAsync(), "Reason"));
    }

    #endregion

    #region Edit lock tests

    // Decisions.md B14: a Closed or Withdrawn claim can't be edited.
    [Theory]
    [InlineData("Closed")]
    [InlineData("Withdrawn")]
    public async Task EditLockedClaim_NotesAndParties_Return422Locked(string finalStatus)
    {
        using var client = await SignInAsync("handler");
        var claimId = await OpenClaimAsync(client);
        using var moved = await PutStatusAsync(client, claimId, new { targetStatus = finalStatus, reason = "Done." });
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);

        using var notes = await client.PutAsJsonAsync($"/api/claims/{claimId}/notes", new { notes = "Late note." });
        using var party = await client.PostAsJsonAsync($"/api/claims/{claimId}/parties", new
        {
            role = "Witness", type = "Person", firstName = "Sam", lastName = "Lee",
        });

        foreach (var response in new[] { notes, party })
        {
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Claim.Locked", out _));
        }
    }

    #endregion

    private Task<HttpClient> SignInAsync(string userName) => _factory.CreateClient().SignInAsAsync(userName);

    /// <summary>A Draft claim without a policy (only Warnings, so it can be opened), with or without its parties.</summary>
    private static async Task<Guid> CreateClaimAsync(HttpClient client, bool withParties = true, string? policyNumber = null)
    {
        var policyId = policyNumber is null ? (Guid?)null : await client.PolicyIdAsync(policyNumber);
        var body = ClaimRequests.ValidBody(policyId);
        if (!withParties)
        {
            body["parties"] = Array.Empty<object>();
        }

        return (await client.CreateClaimAsync(body)).GetProperty("id").GetGuid();
    }

    private static async Task<Guid> OpenClaimAsync(HttpClient client)
    {
        var claimId = await CreateClaimAsync(client);
        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "Open" });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        return claimId;
    }

    private static async Task<Guid> ClosedClaimAsync(HttpClient client)
    {
        var claimId = await OpenClaimAsync(client);
        using var response = await PutStatusAsync(client, claimId, new { targetStatus = "Closed" });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        return claimId;
    }

    private async Task AddTransactionAsync(HttpClient client, Guid claimId, ApprovalStatus approvalStatus)
    {
        var componentId = await _factory.AddReserveComponentAsync(client, claimId, ReserveComponentType.Expense, 0m);
        await _factory.AddReserveTransactionAsync(client, componentId, claimId, approvalStatus);
    }

    private static Task<HttpResponseMessage> PutStatusAsync(HttpClient client, Guid claimId, object body) =>
        client.PutAsJsonAsync($"/api/claims/{claimId}/status", body);

    private static Task<JsonElement> DetailAsync(HttpClient client, Guid claimId) =>
        client.GetFromJsonAsync<JsonElement>($"/api/claims/{claimId}");

    private static Guid IssueId(JsonElement detail, string code) =>
        detail.GetProperty("validationIssues").EnumerateArray().Single(i => i.GetProperty("code").GetString() == code).GetProperty("id").GetGuid();

    private static IEnumerable<string?> ErrorMessages(JsonElement problem, string key) =>
        problem.GetProperty("errors").GetProperty(key).EnumerateArray().Select(e => e.GetString());

    private static IEnumerable<string?> AuditTypes(JsonElement detail) =>
        detail.GetProperty("recentAuditEntries").EnumerateArray().Select(e => e.GetProperty("eventType").GetString());
}
