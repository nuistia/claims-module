using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClaimsModule.IntegrationTests.Infrastructure;

namespace ClaimsModule.IntegrationTests.Claims;

/// <summary>Changes to a claim after intake: parties, policy, notes, validation issues and the validate call.</summary>
[Collection(ApiTestGroup.Name)]
public class ClaimMaintenanceTests
{
    private readonly ClaimsApiFactory _factory;

    public ClaimMaintenanceTests(ClaimsApiFactory factory)
    {
        _factory = factory;
    }

    #region AddParty tests

    // Spec 10.1 and BR-C-03: adding a Claimant to a claim without one resolves the Critical issue; audited (BR-A-02).
    [Fact]
    public async Task AddParty_ClaimantToClaimWithoutOne_Returns201AndResolvesNoClaimant()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client, withParties: false);

        using var response = await client.PostAsJsonAsync($"/api/claims/{claimId}/parties", new
        {
            role = "Claimant", type = "Person", firstName = "Ann", lastName = "Lee", email = "ann@lee.test",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var partyId = (await response.ReadJsonAsync()).GetProperty("partyId").GetGuid();
        var detail = await DetailAsync(client, claimId);
        var party = Assert.Single(detail.GetProperty("parties").EnumerateArray());
        Assert.Equal(partyId, party.GetProperty("id").GetGuid());
        Assert.Equal("ann@lee.test", party.GetProperty("contactEmail").GetString());
        Assert.Equal("Resolved", IssueStatus(detail, "NO_CLAIMANT"));
        Assert.Contains(AuditTypes(detail), t => t == "PARTY_ADDED");
    }

    // Spec 9.3: the same party rules as at intake, keyed by field.
    [Theory]
    [InlineData("Person", null, "Lee", null, "FirstName")]
    [InlineData("Person", "Ann", null, null, "LastName")]
    [InlineData("Company", null, null, null, "CompanyName")]
    public async Task AddParty_MissingName_Returns422(string type, string? firstName, string? lastName, string? companyName, string errorKey)
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client);

        using var response = await client.PostAsJsonAsync($"/api/claims/{claimId}/parties", new
        {
            role = "Witness", type, firstName, lastName, companyName,
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty(errorKey, out _));
    }

    [Fact]
    public async Task AddParty_UnknownClaim_Returns404()
    {
        using var client = await SignedInClientAsync();

        using var response = await client.PostAsJsonAsync($"/api/claims/{Guid.NewGuid()}/parties", new
        {
            role = "Witness", type = "Person", firstName = "Ann", lastName = "Lee",
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    #region RemoveParty tests

    // Spec 10.1: soft remove; the party stays, inactive, and the removal is audited.
    [Fact]
    public async Task RemoveParty_Witness_Returns204AndDeactivates()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client);
        var witnessId = PartyId(await DetailAsync(client, claimId), "Witness");

        using var response = await client.DeleteAsync($"/api/claims/{claimId}/parties/{witnessId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var detail = await DetailAsync(client, claimId);
        var witness = detail.GetProperty("parties").EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == witnessId);
        Assert.False(witness.GetProperty("isActive").GetBoolean());
        Assert.Contains(AuditTypes(detail), t => t == "PARTY_REMOVED");
    }

    // Spec 10.1: "Returns 422 if removing the last Claimant."
    [Fact]
    public async Task RemoveParty_LastClaimant_Returns422()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client);
        var claimantId = PartyId(await DetailAsync(client, claimId), "Claimant");

        using var response = await client.DeleteAsync($"/api/claims/{claimId}/parties/{claimantId}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Claim.Party.LastClaimant", out _));
    }

    // With a second Claimant the first one can go (BR-P-02 allows several).
    [Fact]
    public async Task RemoveParty_OneOfTwoClaimants_Returns204()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client);
        var firstId = PartyId(await DetailAsync(client, claimId), "Claimant");
        await client.PostAsJsonAsync($"/api/claims/{claimId}/parties", new { role = "Claimant", type = "Person", firstName = "Bo", lastName = "Ek" });

        using var response = await client.DeleteAsync($"/api/claims/{claimId}/parties/{firstId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task RemoveParty_AlreadyRemovedOrUnknown_Returns404()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client);
        var witnessId = PartyId(await DetailAsync(client, claimId), "Witness");
        await client.DeleteAsync($"/api/claims/{claimId}/parties/{witnessId}");

        using var again = await client.DeleteAsync($"/api/claims/{claimId}/parties/{witnessId}");
        using var unknown = await client.DeleteAsync($"/api/claims/{claimId}/parties/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    #endregion

    #region LinkPolicy tests

    // BR-C-06: linking resolves the "no policy" Warning and copies the policy's number and client; audited.
    [Fact]
    public async Task LinkPolicy_ClaimWithoutPolicy_Returns204AndResolvesWarning()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client);
        var meridian = await client.PolicyIdAsync(ClaimRequests.MeridianPolicyNumber);

        using var response = await client.PutAsJsonAsync($"/api/claims/{claimId}/policy", new { policyId = meridian });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var detail = await DetailAsync(client, claimId);
        Assert.Equal(meridian, detail.GetProperty("policyId").GetGuid());
        Assert.Equal(ClaimRequests.MeridianPolicyNumber, detail.GetProperty("policyNumber").GetString());
        Assert.Equal("Meridian Transport LLC", detail.GetProperty("clientName").GetString());
        Assert.Equal("Resolved", IssueStatus(detail, "NO_POLICY_LINKED"));
        Assert.Null(IssueStatus(detail, "LOSS_DATE_OUTSIDE_POLICY_PERIOD"));
        Assert.Contains(AuditTypes(detail), t => t == "POLICY_LINKED");
    }

    // BR-C-02: the loss date is checked against the newly linked policy.
    [Fact]
    public async Task LinkPolicy_PolicyNotCoveringLossDate_AddsWarning()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client);
        var archived = await client.PolicyIdAsync(ClaimRequests.ArchivedPolicyNumber);

        await client.PutAsJsonAsync($"/api/claims/{claimId}/policy", new { policyId = archived });

        Assert.Equal("Open", IssueStatus(await DetailAsync(client, claimId), "LOSS_DATE_OUTSIDE_POLICY_PERIOD"));
    }

    [Fact]
    public async Task LinkPolicy_PolicyAlreadyLinked_Returns422()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client);
        await client.PutAsJsonAsync($"/api/claims/{claimId}/policy", new { policyId = await client.PolicyIdAsync(ClaimRequests.MeridianPolicyNumber) });

        using var response = await client.PutAsJsonAsync($"/api/claims/{claimId}/policy", new { policyId = await client.PolicyIdAsync("POL-2024-001002") });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Claim.Policy.AlreadyLinked", out _));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LinkPolicy_UnknownOrMissingPolicy_Returns422(bool sendUnknownId)
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client);
        object body = sendUnknownId ? new { policyId = Guid.NewGuid() } : new { };

        using var response = await client.PutAsJsonAsync($"/api/claims/{claimId}/policy", body);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("PolicyId", out _));
    }

    #endregion

    #region UpdateNotes tests

    // Spec 11.3: editable notes, stored trimmed; the change is audited with old and new text.
    [Fact]
    public async Task UpdateNotes_NewText_Returns204StoresTrimmedAndAudits()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client);

        using var response = await client.PutAsJsonAsync($"/api/claims/{claimId}/notes", new { notes = "  Adjuster visit booked.  " });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var detail = await DetailAsync(client, claimId);
        Assert.Equal("Adjuster visit booked.", detail.GetProperty("notes").GetString());
        var entry = detail.GetProperty("recentAuditEntries").EnumerateArray().First(e => e.GetProperty("eventType").GetString() == "CLAIM_NOTES_UPDATED");
        Assert.Contains("Adjuster visit booked.", entry.GetProperty("newValue").GetString(), StringComparison.Ordinal);
    }

    // Boundary values: 4000 characters (also with spaces around them) fit; 4001 don't.
    [Theory]
    [InlineData(4000, 0, HttpStatusCode.NoContent)]
    [InlineData(4000, 2, HttpStatusCode.NoContent)]
    [InlineData(4001, 0, HttpStatusCode.UnprocessableEntity)]
    public async Task UpdateNotes_Length_Boundary(int length, int surroundingSpaces, HttpStatusCode expected)
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client);
        var spaces = new string(' ', surroundingSpaces);

        using var response = await client.PutAsJsonAsync($"/api/claims/{claimId}/notes", new { notes = spaces + new string('n', length) + spaces });

        Assert.Equal(expected, response.StatusCode);
    }

    #endregion

    #region AcknowledgeValidationIssue tests

    // BR-C-02: a Warning is acknowledged by a person, who is recorded; audited.
    [Fact]
    public async Task Acknowledge_OpenWarning_Returns204AndAudits()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client);
        var issueId = IssueId(await DetailAsync(client, claimId), "NO_POLICY_LINKED");

        using var response = await client.PostAsync($"/api/claims/{claimId}/validation-issues/{issueId}/acknowledge", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var detail = await DetailAsync(client, claimId);
        Assert.Equal("Acknowledged", IssueStatus(detail, "NO_POLICY_LINKED"));
        Assert.Contains(AuditTypes(detail), t => t == "VALIDATION_ISSUE_ACKNOWLEDGED");
    }

    [Fact]
    public async Task Acknowledge_CriticalIssue_Returns422()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client, withParties: false);
        var issueId = IssueId(await DetailAsync(client, claimId), "NO_CLAIMANT");

        using var response = await client.PostAsync($"/api/claims/{claimId}/validation-issues/{issueId}/acknowledge", null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Claim.ValidationIssue.CriticalMustBeWaived", out _));
    }

    [Fact]
    public async Task Acknowledge_Twice_Returns422NotOpen()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client);
        var issueId = IssueId(await DetailAsync(client, claimId), "NO_POLICY_LINKED");
        await client.PostAsync($"/api/claims/{claimId}/validation-issues/{issueId}/acknowledge", null);

        using var response = await client.PostAsync($"/api/claims/{claimId}/validation-issues/{issueId}/acknowledge", null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Claim.ValidationIssue.NotOpen", out _));
    }

    [Fact]
    public async Task Acknowledge_UnknownIssue_Returns404()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client);

        using var response = await client.PostAsync($"/api/claims/{claimId}/validation-issues/{Guid.NewGuid()}/acknowledge", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    #region WaiveValidationIssue tests

    // Spec 4.2 "or all waived": a Critical issue is waived with a reason; audited (decisions.md D8).
    [Fact]
    public async Task Waive_OpenCriticalWithReason_Returns204AndStoresReason()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client, withParties: false);
        var issueId = IssueId(await DetailAsync(client, claimId), "NO_CLAIMANT");

        using var response = await client.PostAsJsonAsync(
            $"/api/claims/{claimId}/validation-issues/{issueId}/waive", new { reason = " Claimant details follow by post. " });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var detail = await DetailAsync(client, claimId);
        var issue = detail.GetProperty("validationIssues").EnumerateArray().Single(i => i.GetProperty("code").GetString() == "NO_CLAIMANT");
        Assert.Equal("Waived", issue.GetProperty("status").GetString());
        Assert.Equal("Claimant details follow by post.", issue.GetProperty("waiveReason").GetString());
        Assert.Contains(AuditTypes(detail), t => t == "VALIDATION_ISSUE_WAIVED");
    }

    // Boundary values on the reason: required, at most 500 characters after trimming.
    [Theory]
    [InlineData(null, HttpStatusCode.UnprocessableEntity)]
    [InlineData("   ", HttpStatusCode.UnprocessableEntity)]
    [InlineData("x", HttpStatusCode.NoContent)]
    [InlineData("500", HttpStatusCode.NoContent)]
    [InlineData("501", HttpStatusCode.UnprocessableEntity)]
    public async Task Waive_Reason_Boundary(string? reason, HttpStatusCode expected)
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client, withParties: false);
        var issueId = IssueId(await DetailAsync(client, claimId), "NO_CLAIMANT");
        var body = reason switch
        {
            "500" => new string('r', 500),
            "501" => new string('r', 501),
            _ => reason,
        };

        using var response = await client.PostAsJsonAsync($"/api/claims/{claimId}/validation-issues/{issueId}/waive", new { reason = body });

        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.UnprocessableEntity)
        {
            Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Reason", out _));
        }
    }

    [Fact]
    public async Task Waive_Warning_Returns422()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client);
        var issueId = IssueId(await DetailAsync(client, claimId), "NO_POLICY_LINKED");

        using var response = await client.PostAsJsonAsync($"/api/claims/{claimId}/validation-issues/{issueId}/waive", new { reason = "Not needed." });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Claim.ValidationIssue.WarningNotWaivable", out _));
    }

    #endregion

    #region Validate tests

    // Spec 5.4: a complete claim on a covering policy has no issues.
    [Fact]
    public async Task Validate_CompleteClaim_ReturnsNoIssues()
    {
        using var client = await SignedInClientAsync();
        var claimId = await CreateClaimAsync(client, policyNumber: ClaimRequests.MeridianPolicyNumber);

        using var response = await client.PostAsync($"/api/claims/{claimId}/validate", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, (await response.ReadJsonAsync()).GetArrayLength());
    }

    // Spec 5.4: re-running the checks after fixes resolves what no longer applies and keeps decisions already taken.
    [Fact]
    public async Task Validate_AfterChanges_ReturnsCurrentIssueStatuses()
    {
        using var client = await SignedInClientAsync();
        var body = ClaimRequests.ValidBody(policyId: null);
        body["parties"] = Array.Empty<object>();
        body["riskObjects"] = Array.Empty<object>();
        var claimId = (await client.CreateClaimAsync(body)).GetProperty("id").GetGuid();
        var noRiskObjects = IssueId(await DetailAsync(client, claimId), "NO_RISK_OBJECTS");
        await client.PostAsync($"/api/claims/{claimId}/validation-issues/{noRiskObjects}/acknowledge", null);
        await client.PostAsJsonAsync($"/api/claims/{claimId}/parties", new { role = "Claimant", type = "Person", firstName = "Ann", lastName = "Lee" });

        using var response = await client.PostAsync($"/api/claims/{claimId}/validate", null);

        var statuses = (await response.ReadJsonAsync()).EnumerateArray()
            .ToDictionary(i => i.GetProperty("code").GetString()!, i => i.GetProperty("status").GetString());
        Assert.Equal("Resolved", statuses["NO_CLAIMANT"]);
        Assert.Equal("Open", statuses["NO_POLICY_LINKED"]);
        Assert.Equal("Acknowledged", statuses["NO_RISK_OBJECTS"]);
        Assert.Equal(3, statuses.Count);
    }

    [Fact]
    public async Task Validate_UnknownClaim_Returns404()
    {
        using var client = await SignedInClientAsync();

        using var response = await client.PostAsync($"/api/claims/{Guid.NewGuid()}/validate", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    private Task<HttpClient> SignedInClientAsync() => _factory.CreateClient().SignInAsAsync("handler");

    /// <summary>A claim without a policy (so it has the "no policy" Warning), with or without its parties.</summary>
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

    private static Task<JsonElement> DetailAsync(HttpClient client, Guid claimId) =>
        client.GetFromJsonAsync<JsonElement>($"/api/claims/{claimId}");

    private static Guid PartyId(JsonElement detail, string role) =>
        detail.GetProperty("parties").EnumerateArray().First(p => p.GetProperty("partyRole").GetString() == role).GetProperty("id").GetGuid();

    private static Guid IssueId(JsonElement detail, string code) =>
        detail.GetProperty("validationIssues").EnumerateArray().Single(i => i.GetProperty("code").GetString() == code).GetProperty("id").GetGuid();

    private static string? IssueStatus(JsonElement detail, string code) =>
        detail.GetProperty("validationIssues").EnumerateArray()
            .Where(i => i.GetProperty("code").GetString() == code)
            .Select(i => i.GetProperty("status").GetString())
            .SingleOrDefault();

    private static IEnumerable<string?> AuditTypes(JsonElement detail) =>
        detail.GetProperty("recentAuditEntries").EnumerateArray().Select(e => e.GetProperty("eventType").GetString());
}
