using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClaimsModule.IntegrationTests.Claims;
using ClaimsModule.Infrastructure.Reserves;
using ClaimsModule.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace ClaimsModule.IntegrationTests.Reserves;

/// <summary>
/// The reserve endpoints (spec 10.2) over HTTP: authority tiers (spec 6.3), the approval workflow (spec 6.4),
/// the reserve rules BR-R-01 to BR-R-05, the audit entries (spec 14.1) and the initial reserve at intake.
/// </summary>
[Collection(ApiTestGroup.Name)]
public class ReserveEndpointsTests
{
    private const string SelfApprovalMessage = "Self-approval is not permitted.";
    private const string InsufficientAuthorityMessage = "Your role does not have authority to approve this reserve amount.";
    private const string ClaimLimitWarning = "Total reserves will exceed $10,000,000. Manager override required.";

    private readonly ClaimsApiFactory _factory;

    public ReserveEndpointsTests(ClaimsApiFactory factory)
    {
        _factory = factory;
    }

    #region Submit tests

    // Spec 6.3 boundary values: up to $10,000 is auto-approved; then Supervisor up to $100,000; above, Manager.
    [Theory]
    [InlineData(10_000, "AutoApproved", "None")]
    [InlineData(10_000.01, "PendingApproval", "Supervisor")]
    [InlineData(100_000, "PendingApproval", "Supervisor")]
    [InlineData(100_000.01, "PendingApproval", "Manager")]
    public async Task Submit_AuthorityTiers_Boundary(double amount, string approvalStatus, string requiredAuthority)
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);

        using var response = await SubmitAsync(handler, claimId, "Indemnity", (decimal)amount);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.ReadJsonAsync();
        var transaction = body.GetProperty("transaction");
        Assert.Equal(approvalStatus, transaction.GetProperty("approvalStatus").GetString());
        Assert.Equal(requiredAuthority, transaction.GetProperty("requiredAuthority").GetString());
        Assert.Equal("Add", transaction.GetProperty("transactionType").GetString());
        Assert.Equal("Indemnity", transaction.GetProperty("componentType").GetString());
        Assert.Equal("Claims Handler", transaction.GetProperty("submittedByName").GetString());
        Assert.Empty(body.GetProperty("warnings").EnumerateArray());
    }

    // Spec 6.5: an approved transaction waits for GL posting; the balance is the approved sum (spec 6.6).
    [Fact]
    public async Task Submit_AutoApproved_UpdatesBalanceQueuesPostingAndAudits()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);

        using var response = await SubmitAsync(handler, claimId, "Expense", 4_000m);

        var transaction = (await response.ReadJsonAsync()).GetProperty("transaction");
        Assert.Equal("Pending", transaction.GetProperty("postingStatus").GetString());
        Assert.Equal(0m, transaction.GetProperty("previousBalance").GetDecimal());
        Assert.Equal(4_000m, transaction.GetProperty("newBalance").GetDecimal());
        Assert.StartsWith("Reserve:", transaction.GetProperty("idempotencyKey").GetString(), StringComparison.Ordinal);
        Assert.Equal(4_000m, Component(await ReservesAsync(handler, claimId), "Expense").GetProperty("currentAmount").GetDecimal());

        var audit = AuditEntries(await DetailAsync(handler, claimId)).ToList();
        var transactionId = transaction.GetProperty("id").GetGuid();
        Assert.Contains(audit, e => e.Type == "RESERVE_CREATED" && e.RelatedId == transactionId);
        Assert.Contains(audit, e => e.Type == "RESERVE_AUTO_APPROVED" && e.RelatedId == transactionId);
    }

    // Spec 6.2: SubrogationRecoverable may be negative (BR-R-01).
    [Fact]
    public async Task Submit_NegativeSubrogation_IsAutoApproved()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);

        using var response = await SubmitAsync(handler, claimId, "SubrogationRecoverable", -8_000m);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(-8_000m, Component(await ReservesAsync(handler, claimId), "SubrogationRecoverable").GetProperty("currentAmount").GetDecimal());
    }

    // BR-R-01, with the spec 8 message.
    [Fact]
    public async Task Submit_NegativeAddOnIndemnity_Returns422()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);

        using var response = await SubmitAsync(handler, claimId, "Indemnity", -1m);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("Reserve amount must be greater than zero.", ErrorMessages(await response.ReadJsonAsync(), "Amount").Single());
    }

    [Fact]
    public async Task Submit_MissingReason_Returns422()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);

        using var response = await handler.PostAsJsonAsync(
            $"/api/claims/{claimId}/reserves", new { component = "Indemnity", amount = 1_000m });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.NotEmpty(ErrorMessages(await response.ReadJsonAsync(), "ChangeReason"));
    }

    // BR-C-06: no reserves without a linked policy, with the spec's message.
    [Fact]
    public async Task Submit_ClaimWithoutPolicy_Returns422PolicyRequired()
    {
        using var handler = await SignInAsync("handler");
        var claimId = (await handler.CreateClaimAsync(ClaimRequests.ValidBody(null))).GetProperty("id").GetGuid();

        using var response = await SubmitAsync(handler, claimId, "Indemnity", 1_000m);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(
            "No policy linked — claim requires policy association before financial actions are permitted.",
            ErrorMessages(await response.ReadJsonAsync(), "Reserve.PolicyRequired").Single());
    }

    // Decision B22: only an Add opens a component.
    [Theory]
    [InlineData("Adjust", 1_000)]
    [InlineData("Reverse", null)]
    public async Task Submit_AdjustOrReverseOnUnopenedComponent_Returns422(string transactionType, int? amount)
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);

        using var response = await handler.PostAsJsonAsync($"/api/claims/{claimId}/reserves", new
        {
            component = "ALAE", amount = (decimal?)amount, changeReason = "Change.", transactionType,
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.NotEmpty(ErrorMessages(await response.ReadJsonAsync(), "Component"));
    }

    // Decision B20: a reversal takes the balance back to zero.
    [Fact]
    public async Task Submit_Reverse_TakesBalanceToZero()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        await SubmitAsync(handler, claimId, "Expense", 8_000m);

        using var response = await handler.PostAsJsonAsync($"/api/claims/{claimId}/reserves", new
        {
            component = "Expense", changeReason = "Estimate withdrawn.", transactionType = "Reverse",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var transaction = (await response.ReadJsonAsync()).GetProperty("transaction");
        Assert.Equal(-8_000m, transaction.GetProperty("amount").GetDecimal());
        Assert.Equal(0m, transaction.GetProperty("newBalance").GetDecimal());
    }

    // Decision B14: a Closed claim takes no new reserves.
    [Fact]
    public async Task Submit_ClosedClaim_Returns422Locked()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        using var opened = await handler.PutAsJsonAsync($"/api/claims/{claimId}/status", new { targetStatus = "Open" });
        using var closed = await handler.PutAsJsonAsync($"/api/claims/{claimId}/status", new { targetStatus = "Closed" });
        Assert.Equal(HttpStatusCode.NoContent, closed.StatusCode);

        using var response = await SubmitAsync(handler, claimId, "Indemnity", 1_000m);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Claim.Locked", out _));
    }

    [Fact]
    public async Task Submit_UnknownClaim_Returns404()
    {
        using var handler = await SignInAsync("handler");

        using var response = await SubmitAsync(handler, Guid.NewGuid(), "Indemnity", 1_000m);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    #region Claim limit tests

    // BR-R-05 (decisions.md B18): exactly $10M is allowed; one dollar more is saved with the warning, waits for a
    // Manager and can't be approved until a Manager sets the override.
    [Fact]
    public async Task ClaimLimit_AboveTenMillion_NeedsManagerOverrideBeforeApproval()
    {
        using var handler = await SignInAsync("handler");
        using var manager = await SignInAsync("manager");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        var tenMillion = await TransactionIdAsync(await SubmitAsync(handler, claimId, "Indemnity", 10_000_000m));
        using var atLimit = await ApproveAsync(manager, claimId, tenMillion);
        Assert.Equal(HttpStatusCode.OK, atLimit.StatusCode);

        using var submitted = await SubmitAsync(handler, claimId, "Expense", 1m);
        var body = await submitted.ReadJsonAsync();
        var overLimitId = body.GetProperty("transaction").GetProperty("id").GetGuid();
        using var refused = await ApproveAsync(manager, claimId, overLimitId);
        using var overrideSet = await manager.PutAsync($"/api/claims/{claimId}/reserve-limit-override", null);
        using var approved = await ApproveAsync(manager, claimId, overLimitId);

        Assert.Equal(ClaimLimitWarning, body.GetProperty("warnings").EnumerateArray().Single().GetString());
        Assert.Equal("Manager", body.GetProperty("transaction").GetProperty("requiredAuthority").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.True((await refused.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Reserve.ClaimLimitOverrideRequired", out _));
        Assert.Equal(HttpStatusCode.NoContent, overrideSet.StatusCode);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);

        var reserves = await ReservesAsync(handler, claimId);
        Assert.True(reserves.GetProperty("reserveLimitOverride").GetBoolean());
        Assert.Equal(10_000_001m, reserves.GetProperty("totalReserves").GetDecimal());
        Assert.Contains(AuditEntries(await DetailAsync(handler, claimId)), e => e.Type == "RESERVE_LIMIT_OVERRIDE_SET");
    }

    // Spec 3: only a Manager sets the override.
    [Theory]
    [InlineData("handler")]
    [InlineData("supervisor")]
    public async Task ClaimLimit_OverrideBelowManager_Returns403(string userName)
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        using var user = await SignInAsync(userName);

        using var response = await user.PutAsync($"/api/claims/{claimId}/reserve-limit-override", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    #endregion

    #region Adjust tests

    // Decision B3 and B5: PUT adds an Adjust transaction; a decrease is allowed while the balance stays >= 0.
    [Fact]
    public async Task Adjust_Decrease_AddsAdjustTransaction()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        var componentId = await ComponentIdAsync(await SubmitAsync(handler, claimId, "Indemnity", 8_000m));

        using var response = await AdjustAsync(handler, claimId, componentId, -3_000m);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var transaction = (await response.ReadJsonAsync()).GetProperty("transaction");
        Assert.Equal("Adjust", transaction.GetProperty("transactionType").GetString());
        Assert.Equal(5_000m, transaction.GetProperty("newBalance").GetDecimal());
        Assert.Equal(2, (await ReservesAsync(handler, claimId)).GetProperty("transactions").GetArrayLength());
    }

    // Decision B5 boundary: down to exactly zero is allowed, below it is not.
    [Theory]
    [InlineData(-8_000, HttpStatusCode.Created)]
    [InlineData(-8_000.01, HttpStatusCode.UnprocessableEntity)]
    public async Task Adjust_BalanceFloor_Boundary(double amount, HttpStatusCode expected)
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        var componentId = await ComponentIdAsync(await SubmitAsync(handler, claimId, "Indemnity", 8_000m));

        using var response = await AdjustAsync(handler, claimId, componentId, (decimal)amount);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Adjust_UnknownComponent_Returns404()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);

        using var response = await AdjustAsync(handler, claimId, Guid.NewGuid(), 1_000m);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    #region Approve tests

    // Spec 6.4: a Supervisor approves within their limit; the balance moves and RESERVE_APPROVED is audited.
    [Fact]
    public async Task Approve_SupervisorWithinLimit_ApprovesAndAudits()
    {
        using var handler = await SignInAsync("handler");
        using var supervisor = await SignInAsync("supervisor");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        var transactionId = await TransactionIdAsync(await SubmitAsync(handler, claimId, "Indemnity", 50_000m));

        using var response = await ApproveAsync(supervisor, claimId, transactionId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var transaction = await response.ReadJsonAsync();
        Assert.Equal("Approved", transaction.GetProperty("approvalStatus").GetString());
        Assert.Equal("Claims Supervisor", transaction.GetProperty("approvedByName").GetString());
        Assert.Equal("Pending", transaction.GetProperty("postingStatus").GetString());
        Assert.Equal(50_000m, Component(await ReservesAsync(handler, claimId), "Indemnity").GetProperty("currentAmount").GetDecimal());
        Assert.Contains(AuditEntries(await DetailAsync(handler, claimId)), e => e.Type == "RESERVE_APPROVED" && e.RelatedId == transactionId);
    }

    // Spec 3 and 10.2: a Handler can't call approve at all.
    [Fact]
    public async Task Approve_Handler_Returns403()
    {
        using var handler = await SignInAsync("handler");
        using var supervisor = await SignInAsync("supervisor");
        var claimId = await CreateClaimWithPolicyAsync(supervisor);
        var transactionId = await TransactionIdAsync(await SubmitAsync(supervisor, claimId, "Indemnity", 50_000m));

        using var response = await ApproveAsync(handler, claimId, transactionId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // BR-R-03, with the spec's message.
    [Fact]
    public async Task Approve_OwnReserve_Returns422SelfApproval()
    {
        using var supervisor = await SignInAsync("supervisor");
        var claimId = await CreateClaimWithPolicyAsync(supervisor);
        var transactionId = await TransactionIdAsync(await SubmitAsync(supervisor, claimId, "Indemnity", 50_000m));

        using var response = await ApproveAsync(supervisor, claimId, transactionId);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(SelfApprovalMessage, ErrorMessages(await response.ReadJsonAsync(), "Reserve.SelfApproval").Single());
    }

    // BR-R-02: above $100,000 a Supervisor is refused with the spec 8 message; a Manager approves.
    [Fact]
    public async Task Approve_AboveSupervisorLimit_NeedsManager()
    {
        using var handler = await SignInAsync("handler");
        using var supervisor = await SignInAsync("supervisor");
        using var manager = await SignInAsync("manager");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        var transactionId = await TransactionIdAsync(await SubmitAsync(handler, claimId, "Indemnity", 100_000.01m));

        using var refused = await ApproveAsync(supervisor, claimId, transactionId);
        using var approved = await ApproveAsync(manager, claimId, transactionId);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal(InsufficientAuthorityMessage, ErrorMessages(await refused.ReadJsonAsync(), "Reserve.InsufficientAuthority").Single());
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
    }

    // Spec 6.4: only a pending transaction can be approved.
    [Fact]
    public async Task Approve_Twice_Returns422NotPending()
    {
        using var handler = await SignInAsync("handler");
        using var supervisor = await SignInAsync("supervisor");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        var transactionId = await TransactionIdAsync(await SubmitAsync(handler, claimId, "Indemnity", 50_000m));
        using var first = await ApproveAsync(supervisor, claimId, transactionId);

        using var second = await ApproveAsync(supervisor, claimId, transactionId);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
        Assert.True((await second.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Reserve.Transaction.NotPending", out _));
    }

    [Fact]
    public async Task Approve_UnknownTransaction_Returns404()
    {
        using var handler = await SignInAsync("handler");
        using var supervisor = await SignInAsync("supervisor");
        var claimId = await CreateClaimWithPolicyAsync(handler);

        using var response = await ApproveAsync(supervisor, claimId, Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    #region Reject tests

    // BR-R-04: rejected with a reason, kept in the history; spec 14.1: the audit's OldValue has the reason.
    [Fact]
    public async Task Reject_WithReason_RejectsAndAuditsReason()
    {
        using var handler = await SignInAsync("handler");
        using var supervisor = await SignInAsync("supervisor");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        var transactionId = await TransactionIdAsync(await SubmitAsync(handler, claimId, "Indemnity", 50_000m));

        using var response = await supervisor.PostAsJsonAsync(
            $"/api/claims/{claimId}/reserves/{transactionId}/reject", new { rejectionReason = "Estimate not supported." });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var transaction = await response.ReadJsonAsync();
        Assert.Equal("Rejected", transaction.GetProperty("approvalStatus").GetString());
        Assert.Equal("Estimate not supported.", transaction.GetProperty("rejectionReason").GetString());
        Assert.Equal("Claims Supervisor", transaction.GetProperty("rejectedByName").GetString());
        var entry = AuditEntries(await DetailAsync(handler, claimId)).Single(e => e.Type == "RESERVE_REJECTED");
        Assert.Contains("Estimate not supported.", entry.OldValue, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Reject_WithoutReason_Returns422()
    {
        using var handler = await SignInAsync("handler");
        using var supervisor = await SignInAsync("supervisor");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        var transactionId = await TransactionIdAsync(await SubmitAsync(handler, claimId, "Indemnity", 50_000m));

        using var response = await supervisor.PostAsJsonAsync($"/api/claims/{claimId}/reserves/{transactionId}/reject", new { });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.NotEmpty(ErrorMessages(await response.ReadJsonAsync(), "RejectionReason"));
    }

    // Decision B19: the submitter retracts instead of rejecting.
    [Fact]
    public async Task Reject_OwnReserve_Returns422()
    {
        using var supervisor = await SignInAsync("supervisor");
        var claimId = await CreateClaimWithPolicyAsync(supervisor);
        var transactionId = await TransactionIdAsync(await SubmitAsync(supervisor, claimId, "Indemnity", 50_000m));

        using var response = await supervisor.PostAsJsonAsync(
            $"/api/claims/{claimId}/reserves/{transactionId}/reject", new { rejectionReason = "Changed my mind." });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Reserve.SelfRejection", out _));
    }

    [Fact]
    public async Task Reject_Handler_Returns403()
    {
        using var handler = await SignInAsync("handler");
        using var supervisor = await SignInAsync("supervisor");
        var claimId = await CreateClaimWithPolicyAsync(supervisor);
        var transactionId = await TransactionIdAsync(await SubmitAsync(supervisor, claimId, "Indemnity", 50_000m));

        using var response = await handler.PostAsJsonAsync(
            $"/api/claims/{claimId}/reserves/{transactionId}/reject", new { rejectionReason = "No." });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    #endregion

    #region Retract tests

    // Spec 6.4: the submitter retracts a pending reserve; it becomes Cancelled and RESERVE_RETRACTED is audited.
    [Fact]
    public async Task Retract_BySubmitter_CancelsAndAudits()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        var transactionId = await TransactionIdAsync(await SubmitAsync(handler, claimId, "Indemnity", 50_000m));

        using var response = await handler.PostAsync($"/api/claims/{claimId}/reserves/{transactionId}/retract", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Cancelled", (await response.ReadJsonAsync()).GetProperty("approvalStatus").GetString());
        Assert.Equal(0m, Component(await ReservesAsync(handler, claimId), "Indemnity").GetProperty("pendingAmount").GetDecimal());
        Assert.Contains(AuditEntries(await DetailAsync(handler, claimId)), e => e.Type == "RESERVE_RETRACTED" && e.RelatedId == transactionId);
    }

    // Spec 6.4 and 12: only the submitter may retract, even a Manager can't.
    [Theory]
    [InlineData("supervisor")]
    [InlineData("manager")]
    public async Task Retract_ByOtherUser_Returns403(string userName)
    {
        using var handler = await SignInAsync("handler");
        using var other = await SignInAsync(userName);
        var claimId = await CreateClaimWithPolicyAsync(handler);
        var transactionId = await TransactionIdAsync(await SubmitAsync(handler, claimId, "Indemnity", 50_000m));

        using var response = await other.PostAsync($"/api/claims/{claimId}/reserves/{transactionId}/retract", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    #endregion

    #region List tests

    // Spec 10.2 and 11.3: a card per component (balance and pending amount) and the history, newest first.
    [Fact]
    public async Task List_ReturnsComponentsAndHistoryNewestFirst()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        await SubmitAsync(handler, claimId, "Indemnity", 5_000m);
        await SubmitAsync(handler, claimId, "Expense", 50_000m);

        var reserves = await ReservesAsync(handler, claimId);

        Assert.Equal(5_000m, reserves.GetProperty("totalReserves").GetDecimal());
        Assert.Equal(["Indemnity", "Expense"], reserves.GetProperty("components").EnumerateArray().Select(c => c.GetProperty("componentType").GetString()));
        Assert.Equal(0m, Component(reserves, "Expense").GetProperty("currentAmount").GetDecimal());
        Assert.Equal(50_000m, Component(reserves, "Expense").GetProperty("pendingAmount").GetDecimal());
        Assert.Equal(["Expense", "Indemnity"], reserves.GetProperty("transactions").EnumerateArray().Select(t => t.GetProperty("componentType").GetString()));
    }

    [Fact]
    public async Task List_UnknownClaim_Returns404()
    {
        using var handler = await SignInAsync("handler");

        using var response = await handler.GetAsync($"/api/claims/{Guid.NewGuid()}/reserves");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    #region Initial reserve tests

    // Spec 5.2 step 3: the initial reserve is created with the claim, under the usual authority rules.
    [Theory]
    [InlineData("Indemnity", 10_000, 10_000, 0)]
    [InlineData("Expense", 10_000.01, 0, 10_000.01)]
    [InlineData("SubrogationRecoverable", -8_000, -8_000, 0)]
    public async Task Create_WithInitialReserve_CreatesReserveWithClaim(string component, double amount, double balance, double pending)
    {
        using var handler = await SignInAsync("handler");
        var body = ClaimRequests.ValidBody(await handler.PolicyIdAsync(ClaimRequests.MeridianPolicyNumber));
        body["initialReserve"] = new { component, amount = (decimal)amount };

        var detail = await handler.CreateClaimAsync(body);

        var card = detail.GetProperty("reserves").EnumerateArray().Single();
        Assert.Equal(component, card.GetProperty("componentType").GetString());
        Assert.Equal((decimal)balance, card.GetProperty("currentAmount").GetDecimal());
        Assert.Equal((decimal)pending, card.GetProperty("pendingAmount").GetDecimal());
        var transaction = (await ReservesAsync(handler, detail.GetProperty("id").GetGuid())).GetProperty("transactions").EnumerateArray().Single();
        Assert.Equal("Initial reserve at FNOL intake.", transaction.GetProperty("changeReason").GetString());
        Assert.Contains(AuditEntries(detail), e => e.Type == "RESERVE_CREATED");
    }

    // BR-C-06 and decisions.md B8: the API rejects an initial reserve without a policy.
    [Fact]
    public async Task Create_InitialReserveWithoutPolicy_Returns422()
    {
        using var handler = await SignInAsync("handler");
        var body = ClaimRequests.ValidBody(null);
        body["initialReserve"] = new { component = "Indemnity", amount = 5_000m };

        using var response = await handler.PostAsJsonAsync("/api/claims", body);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(
            "No policy linked — claim requires policy association before financial actions are permitted.",
            ErrorMessages(await response.ReadJsonAsync(), "PolicyId").Single());
    }

    // BR-R-01 at intake.
    [Theory]
    [InlineData("Indemnity", 0)]
    [InlineData("Indemnity", -1)]
    [InlineData("SubrogationRecoverable", 0)]
    public async Task Create_InitialReserveInvalidAmount_Returns422(string component, int amount)
    {
        using var handler = await SignInAsync("handler");
        var body = ClaimRequests.ValidBody(await handler.PolicyIdAsync(ClaimRequests.MeridianPolicyNumber));
        body["initialReserve"] = new { component, amount = (decimal)amount };

        using var response = await handler.PostAsJsonAsync("/api/claims", body);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.NotEmpty(ErrorMessages(await response.ReadJsonAsync(), "InitialReserve.Amount"));
    }

    #endregion

    #region ReserveAuthority options tests

    // The limits come from the ReserveAuthority section (decisions.md B22): a lower auto-approval limit applies.
    [Fact]
    public async Task Options_ConfiguredLimits_AreUsed()
    {
        JsonElement transaction;
        using (var factory = _factory.WithWebHostBuilder(builder => builder.UseSetting("ReserveAuthority:AutoApprovalLimit", "500")))
        {
            using var handler = await factory.CreateClient().SignInAsAsync("handler");
            var claimId = await CreateClaimWithPolicyAsync(handler);

            using var response = await SubmitAsync(handler, claimId, "Indemnity", 500.01m);
            transaction = (await response.ReadJsonAsync()).GetProperty("transaction").Clone();
        }

        _factory.RestoreHangfireGlobals();
        Assert.Equal("Supervisor", transaction.GetProperty("requiredAuthority").GetString());
    }

    // Negative or out-of-order limits stop the API at start-up instead of on the first reserve.
    [Theory]
    [InlineData("ReserveAuthority:SupervisorLimit", "5000")]
    [InlineData("ReserveAuthority:ClaimTotalLimit", "50000")]
    [InlineData("ReserveAuthority:AutoApprovalLimit", "-1")]
    public void Options_InvalidLimits_FailAtStartup(string key, string value)
    {
        OptionsValidationException error;
        using (var factory = _factory.WithWebHostBuilder(builder => builder.UseSetting(key, value)))
        {
            error = Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
        }

        _factory.RestoreHangfireGlobals();
        Assert.Contains(ReserveAuthorityOptions.InvalidLimitsMessage, error.Message, StringComparison.Ordinal);
    }

    #endregion

    #region Concurrency tests

    // Optimistic concurrency (RowVer on ClaimReserveComponents): a Supervisor and a Manager approve the same pending
    // transaction at the same moment. Exactly one approval wins; the other gets 409 (its save found a changed RowVer)
    // or 422 (it loaded the transaction after the winner committed). The amount counts once in the balance.
    [Fact]
    public async Task Approve_TwoApproversAtOnce_ExactlyOneApproves()
    {
        using var handler = await SignInAsync("handler");
        using var supervisor = await SignInAsync("supervisor");
        using var manager = await SignInAsync("manager");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        var transactionId = await TransactionIdAsync(await SubmitAsync(handler, claimId, "Indemnity", 50_000m));

        var responses = await Task.WhenAll(ApproveAsync(supervisor, claimId, transactionId), ApproveAsync(manager, claimId, transactionId));

        try
        {
            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
            Assert.Single(responses, r => r.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity);
            Assert.Equal(50_000m, Component(await ReservesAsync(handler, claimId), "Indemnity").GetProperty("currentAmount").GetDecimal());
            Assert.Single(AuditEntries(await DetailAsync(handler, claimId)), e => e.Type == "RESERVE_APPROVED");
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    #endregion

    private Task<HttpClient> SignInAsync(string userName) => _factory.CreateClient().SignInAsAsync(userName);

    private static async Task<Guid> CreateClaimWithPolicyAsync(HttpClient client)
    {
        var body = ClaimRequests.ValidBody(await client.PolicyIdAsync(ClaimRequests.MeridianPolicyNumber));
        return (await client.CreateClaimAsync(body)).GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> SubmitAsync(HttpClient client, Guid claimId, string component, decimal amount) =>
        client.PostAsJsonAsync($"/api/claims/{claimId}/reserves", new { component, amount, changeReason = "Estimate from the adjuster." });

    private static Task<HttpResponseMessage> AdjustAsync(HttpClient client, Guid claimId, Guid componentId, decimal amount) =>
        client.PutAsJsonAsync($"/api/claims/{claimId}/reserves/{componentId}", new { amount, changeReason = "Revised estimate." });

    private static Task<HttpResponseMessage> ApproveAsync(HttpClient client, Guid claimId, Guid transactionId) =>
        client.PostAsync($"/api/claims/{claimId}/reserves/{transactionId}/approve", null);

    private static async Task<Guid> TransactionIdAsync(HttpResponseMessage submitted)
    {
        using (submitted)
        {
            Assert.Equal(HttpStatusCode.Created, submitted.StatusCode);
            return (await submitted.ReadJsonAsync()).GetProperty("transaction").GetProperty("id").GetGuid();
        }
    }

    private static async Task<Guid> ComponentIdAsync(HttpResponseMessage submitted)
    {
        using (submitted)
        {
            Assert.Equal(HttpStatusCode.Created, submitted.StatusCode);
            return (await submitted.ReadJsonAsync()).GetProperty("transaction").GetProperty("reserveComponentId").GetGuid();
        }
    }

    private static Task<JsonElement> ReservesAsync(HttpClient client, Guid claimId) =>
        client.GetFromJsonAsync<JsonElement>($"/api/claims/{claimId}/reserves");

    private static Task<JsonElement> DetailAsync(HttpClient client, Guid claimId) =>
        client.GetFromJsonAsync<JsonElement>($"/api/claims/{claimId}");

    private static JsonElement Component(JsonElement reserves, string componentType) =>
        reserves.GetProperty(reserves.TryGetProperty("components", out _) ? "components" : "reserves")
            .EnumerateArray()
            .Single(c => c.GetProperty("componentType").GetString() == componentType);

    private static IEnumerable<string?> ErrorMessages(JsonElement problem, string key) =>
        problem.GetProperty("errors").GetProperty(key).EnumerateArray().Select(e => e.GetString());

    private static IEnumerable<AuditRow> AuditEntries(JsonElement detail) =>
        detail.GetProperty("recentAuditEntries").EnumerateArray().Select(e => new AuditRow(
            e.GetProperty("eventType").GetString(),
            e.TryGetProperty("relatedEntityId", out var related) && related.ValueKind == JsonValueKind.String ? related.GetGuid() : null,
            e.GetProperty("oldValue").ValueKind == JsonValueKind.String ? e.GetProperty("oldValue").GetString() : null));

    private sealed record AuditRow(string? Type, Guid? RelatedId, string? OldValue);
}
