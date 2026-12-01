using System.Text.Json;
using ClaimsModule.Application.Audit.EventHandlers;
using ClaimsModule.Application.Tests.TestDoubles;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Claims.Events;
using ClaimsModule.Domain.Documents.Events;

namespace ClaimsModule.Application.Tests.Audit;

/// <summary>
/// Each domain event writes exactly one audit entry with the spec 14.1 event type (BR-A-02),
/// at the time the event happened, linked to the entity it is about.
/// </summary>
public class DomainEventAuditHandlerTests
{
    private static readonly Guid ClaimId = Guid.NewGuid();
    private static readonly DateTimeOffset OccurredAt = new(2026, 11, 30, 10, 15, 0, TimeSpan.Zero);

    private readonly FakeAuditLogService _auditLog = new();

    #region ClaimCreatedAuditHandler tests

    [Fact]
    public async Task ClaimCreated_WritesClaimCreatedEntryWithClaimNumber()
    {
        var claimNumber = ClaimNumber.Create(2026, 42);

        await new ClaimCreatedAuditHandler(_auditLog).Handle(new ClaimCreated(ClaimId, claimNumber, OccurredAt), default);

        var entry = AssertSingleEntry(AuditEventTypes.ClaimCreated);
        Assert.Null(entry.RelatedEntityId);
        Assert.Equal("CLM-2026-0000042", ReadJson(entry.NewValue, "claimNumber"));
    }

    #endregion

    #region PartyAddedAuditHandler tests

    // BR-P-02: every supported role is audited with its name.
    [Theory]
    [InlineData(PartyRole.Claimant)]
    [InlineData(PartyRole.Insured)]
    [InlineData(PartyRole.ThirdParty)]
    [InlineData(PartyRole.Witness)]
    [InlineData(PartyRole.Attorney)]
    public async Task PartyAdded_WritesPartyAddedEntryForParty(PartyRole role)
    {
        var partyId = Guid.NewGuid();

        await new PartyAddedAuditHandler(_auditLog).Handle(new PartyAdded(ClaimId, partyId, role, OccurredAt), default);

        var entry = AssertSingleEntry(AuditEventTypes.PartyAdded);
        Assert.Equal(partyId, entry.RelatedEntityId);
        Assert.Equal(nameof(ClaimParty), entry.RelatedEntityType);
        Assert.Equal(role.ToString(), ReadJson(entry.NewValue, "partyRole"));
    }

    #endregion

    #region PartyRemovedAuditHandler tests

    [Fact]
    public async Task PartyRemoved_WritesPartyRemovedEntryWithOldAndNewActiveFlag()
    {
        var partyId = Guid.NewGuid();

        await new PartyRemovedAuditHandler(_auditLog).Handle(
            new PartyRemoved(ClaimId, partyId, PartyRole.Claimant, OccurredAt), default);

        var entry = AssertSingleEntry(AuditEventTypes.PartyRemoved);
        Assert.Equal(partyId, entry.RelatedEntityId);
        Assert.Equal("True", ReadJson(entry.OldValue, "isActive"));
        Assert.Equal("False", ReadJson(entry.NewValue, "isActive"));
    }

    #endregion

    #region ValidationIssueRaisedAuditHandler tests

    [Theory]
    [InlineData(ValidationSeverity.Critical)]
    [InlineData(ValidationSeverity.Warning)]
    public async Task ValidationIssueRaised_WritesValidationIssueAddedEntry(ValidationSeverity severity)
    {
        var issueId = Guid.NewGuid();

        await new ValidationIssueRaisedAuditHandler(_auditLog).Handle(
            new ValidationIssueRaised(ClaimId, issueId, ValidationIssueCodes.NoPolicyLinked, severity, OccurredAt), default);

        var entry = AssertSingleEntry(AuditEventTypes.ValidationIssueAdded);
        Assert.Equal(issueId, entry.RelatedEntityId);
        Assert.Equal(nameof(ClaimValidationIssue), entry.RelatedEntityType);
        Assert.Equal(ValidationIssueCodes.NoPolicyLinked, ReadJson(entry.NewValue, "code"));
        Assert.Equal(severity.ToString(), ReadJson(entry.NewValue, "severity"));
    }

    #endregion

    #region ValidationIssueWaivedAuditHandler tests

    // Decisions D8: a waiver keeps who waived it (the acting user, stamped by the service) and why.
    [Fact]
    public async Task ValidationIssueWaived_WritesWaivedEntryWithReason()
    {
        var issueId = Guid.NewGuid();

        await new ValidationIssueWaivedAuditHandler(_auditLog).Handle(
            new ValidationIssueWaived(ClaimId, issueId, ValidationIssueCodes.NoClaimant, Guid.NewGuid(), "Claimant confirmed by phone.", OccurredAt),
            default);

        var entry = AssertSingleEntry(AuditEventTypes.ValidationIssueWaived);
        Assert.Equal(issueId, entry.RelatedEntityId);
        Assert.Equal("Claimant confirmed by phone.", ReadJson(entry.NewValue, "reason"));
    }

    #endregion

    #region DocumentUploadedAuditHandler tests

    // Spec 13: DOCUMENT_UPLOADED with RelatedEntityId = documentId.
    [Fact]
    public async Task DocumentUploaded_WritesDocumentUploadedEntryForDocument()
    {
        var documentId = Guid.NewGuid();

        await new DocumentUploadedAuditHandler(_auditLog).Handle(
            new DocumentUploaded(ClaimId, documentId, "police-report.pdf", OccurredAt), default);

        var entry = AssertSingleEntry(AuditEventTypes.DocumentUploaded);
        Assert.Equal(documentId, entry.RelatedEntityId);
        Assert.Equal("police-report.pdf", ReadJson(entry.NewValue, "documentName"));
    }

    #endregion

    #region ValidationIssueAcknowledgedAuditHandler tests

    [Fact]
    public async Task ValidationIssueAcknowledged_WritesAcknowledgedEntryForIssue()
    {
        var issueId = Guid.NewGuid();

        await new ValidationIssueAcknowledgedAuditHandler(_auditLog).Handle(
            new ValidationIssueAcknowledged(ClaimId, issueId, ValidationIssueCodes.NoRiskObjects, Guid.NewGuid(), OccurredAt), default);

        var entry = AssertSingleEntry(AuditEventTypes.ValidationIssueAcknowledged);
        Assert.Equal(issueId, entry.RelatedEntityId);
        Assert.Equal(nameof(ClaimValidationIssue), entry.RelatedEntityType);
        Assert.Equal(ValidationIssueCodes.NoRiskObjects, ReadJson(entry.NewValue, "code"));
    }

    #endregion

    #region PolicyLinkedAuditHandler tests

    // BR-C-06: linking a policy after intake is recorded with the policy it links.
    [Fact]
    public async Task PolicyLinked_WritesPolicyLinkedEntryForPolicy()
    {
        var policyId = Guid.NewGuid();

        await new PolicyLinkedAuditHandler(_auditLog).Handle(new PolicyLinked(ClaimId, policyId, "POL-2024-001001", OccurredAt), default);

        var entry = AssertSingleEntry(AuditEventTypes.PolicyLinked);
        Assert.Equal(policyId, entry.RelatedEntityId);
        Assert.Equal("Policy", entry.RelatedEntityType);
        Assert.Equal("POL-2024-001001", ReadJson(entry.NewValue, "policyNumber"));
    }

    #endregion

    #region ClaimNotesUpdatedAuditHandler tests

    [Fact]
    public async Task ClaimNotesUpdated_WritesOldAndNewNotes()
    {
        await new ClaimNotesUpdatedAuditHandler(_auditLog).Handle(new ClaimNotesUpdated(ClaimId, "Old", "New", OccurredAt), default);

        var entry = AssertSingleEntry(AuditEventTypes.ClaimNotesUpdated);
        Assert.Equal("Claim notes updated.", entry.Description);
        Assert.Equal("Old", ReadJson(entry.OldValue, "notes"));
        Assert.Equal("New", ReadJson(entry.NewValue, "notes"));
    }

    [Fact]
    public async Task ClaimNotesUpdated_Cleared_SaysCleared()
    {
        await new ClaimNotesUpdatedAuditHandler(_auditLog).Handle(new ClaimNotesUpdated(ClaimId, "Old", null, OccurredAt), default);

        var entry = AssertSingleEntry(AuditEventTypes.ClaimNotesUpdated);
        Assert.Equal("Claim notes cleared.", entry.Description);
        Assert.Null(ReadJson(entry.NewValue, "notes"));
    }

    #endregion

    #region ClaimStatusChangedAuditHandler tests

    // Spec 14.1: STATUS_CHANGED with OldValue = previous status and NewValue = new status.
    [Fact]
    public async Task ClaimStatusChanged_WritesStatusChangedWithOldAndNewStatus()
    {
        await new ClaimStatusChangedAuditHandler(_auditLog).Handle(
            new ClaimStatusChanged(ClaimId, ClaimStatus.Draft, ClaimStatus.Open, null, OccurredAt), default);

        var entry = AssertSingleEntry(AuditEventTypes.StatusChanged);
        Assert.Equal("Status changed from Draft to Open.", entry.Description);
        Assert.Equal("Draft", ReadJson(entry.OldValue, "status"));
        Assert.Equal("Open", ReadJson(entry.NewValue, "status"));
        Assert.Null(ReadJson(entry.NewValue, "reason"));
    }

    // Spec 14.1: CLAIM_CLOSED "NewValue includes closure reason", next to STATUS_CHANGED.
    [Fact]
    public async Task ClaimStatusChanged_ToClosed_AlsoWritesClaimClosedWithReason()
    {
        await new ClaimStatusChangedAuditHandler(_auditLog).Handle(
            new ClaimStatusChanged(ClaimId, ClaimStatus.Open, ClaimStatus.Closed, "Settled.", OccurredAt), default);

        Assert.Equal([AuditEventTypes.StatusChanged, AuditEventTypes.ClaimClosed], _auditLog.Entries.Select(e => e.EventType));
        var closed = _auditLog.Entries[1];
        Assert.Equal(ClaimId, closed.ClaimId);
        Assert.Equal(OccurredAt, closed.OccurredAt);
        Assert.Equal("Settled.", ReadJson(closed.NewValue, "reason"));
    }

    // Spec 14.1: CLAIM_REOPENED "NewValue includes reopen reason", next to STATUS_CHANGED.
    [Fact]
    public async Task ClaimStatusChanged_ToReopened_AlsoWritesClaimReopenedWithReason()
    {
        await new ClaimStatusChangedAuditHandler(_auditLog).Handle(
            new ClaimStatusChanged(ClaimId, ClaimStatus.Closed, ClaimStatus.Reopened, "New evidence.", OccurredAt), default);

        Assert.Equal([AuditEventTypes.StatusChanged, AuditEventTypes.ClaimReopened], _auditLog.Entries.Select(e => e.EventType));
        Assert.Equal("New evidence.", ReadJson(_auditLog.Entries[1].NewValue, "reason"));
    }

    // Withdrawal has no event type of its own in spec 14.1: its reason goes on STATUS_CHANGED.
    [Fact]
    public async Task ClaimStatusChanged_ToWithdrawn_WritesOnlyStatusChangedWithReason()
    {
        await new ClaimStatusChangedAuditHandler(_auditLog).Handle(
            new ClaimStatusChanged(ClaimId, ClaimStatus.Open, ClaimStatus.Withdrawn, "Claimant withdrew.", OccurredAt), default);

        var entry = AssertSingleEntry(AuditEventTypes.StatusChanged);
        Assert.Equal("Claimant withdrew.", ReadJson(entry.NewValue, "reason"));
    }

    #endregion

    private Application.Abstractions.Audit.AuditEntry AssertSingleEntry(string eventType)
    {
        var entry = Assert.Single(_auditLog.Entries);
        Assert.Equal(eventType, entry.EventType);
        Assert.Equal(ClaimId, entry.ClaimId);
        Assert.Equal(OccurredAt, entry.OccurredAt);
        Assert.False(string.IsNullOrWhiteSpace(entry.Description));
        return entry;
    }

    private static string? ReadJson(string? json, string property)
    {
        Assert.NotNull(json);
        using var document = JsonDocument.Parse(json);
        var value = document.RootElement.GetProperty(property);
        return value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean().ToString() : value.GetString();
    }
}
