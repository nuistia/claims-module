using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Claims.Events;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.ReferenceData;

namespace ClaimsModule.Domain.Claims;

/// <summary>
/// The Claim aggregate root (spec 9.1). Owns the loss event, parties, risk objects and validation issues,
/// because status changes depend on them and must be checked together.
/// </summary>
/// <remarks>
/// Reserves (<see cref="Reserves.ReserveComponent"/>) and documents are separate aggregates that point here by
/// <see cref="Entity.Id"/>. Status transitions and the reserve limit override are added with their commands.
/// </remarks>
public sealed class Claim : AggregateRoot
{
    public const int PolicyNumberMaxLength = 50;
    public const int ClientNameMaxLength = 255;
    public const int ClosureReasonMaxLength = 500;

    /// <summary>
    /// Not in the spec, and the column has no limit: every edit copies the old and new text into the append-only
    /// audit log, so the text is capped here (decisions.md B13).
    /// </summary>
    public const int NotesMaxLength = 4000;

    private readonly List<ClaimParty> _parties = [];
    private readonly List<ClaimRiskObject> _riskObjects = [];
    private readonly List<ClaimValidationIssue> _validationIssues = [];

    private Claim()
    {
        // For EF Core.
    }

    private Claim(ClaimNumber claimNumber, Policy? policy, ClaimSeverity severity, DateTimeOffset reportedDate)
    {
        ClaimNumber = claimNumber;
        PolicyId = policy?.Id;
        PolicyNumber = policy?.PolicyNumber;
        ClientName = policy?.ClientName;
        Status = ClaimStatus.Draft;
        Severity = severity;
        ReportedDate = reportedDate;
    }

    public ClaimNumber ClaimNumber { get; private set; }

    public Guid? PolicyId { get; private set; }

    /// <summary>Copied from the linked policy for display.</summary>
    public string? PolicyNumber { get; private set; }

    /// <summary>The policyholder's name, copied from the linked policy for display.</summary>
    public string? ClientName { get; private set; }

    public ClaimStatus Status { get; private set; }

    public ClaimSeverity Severity { get; private set; }

    /// <summary>When the FNOL was received.</summary>
    public DateTimeOffset ReportedDate { get; private set; }

    public Guid? AssignedHandlerId { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>Why the claim was closed or withdrawn. Both are terminal reasons, so they share this column.</summary>
    public string? ClosureReason { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>Set by a Manager to allow approved reserves above $10M in total (BR-R-05).</summary>
    public bool ReserveLimitOverride { get; private set; }

    /// <summary>
    /// Raised on every reserve change (submit, approve, reject, retract). Changing it changes the claim's
    /// row version, so concurrent reserve changes and claim status changes on the same claim conflict (409)
    /// instead of both passing their checks: two approvals can't both pass the $10M cap, and a close can't
    /// pass "no pending reserves" (CC-01) while a reserve is being submitted. See docs/decisions.md, T1.
    /// </summary>
    public int ReserveVersion { get; private set; }

    public LossEvent LossEvent { get; private set; } = null!;

    public IReadOnlyCollection<ClaimParty> Parties => _parties.AsReadOnly();

    public IReadOnlyCollection<ClaimRiskObject> RiskObjects => _riskObjects.AsReadOnly();

    public IReadOnlyCollection<ClaimValidationIssue> ValidationIssues => _validationIssues.AsReadOnly();

    public bool HasPolicy => PolicyId.HasValue;

    public bool HasActiveClaimant => _parties.Exists(p => p.IsActive && p.PartyRole == PartyRole.Claimant);

    /// <summary>
    /// Records a new claim in Draft (FNOL). Parties and risk objects are added afterwards, in the same transaction.
    /// </summary>
    /// <param name="claimNumber">The number taken from the database counter.</param>
    /// <param name="policy">The linked policy, or null for "Unknown Policy" intake.</param>
    /// <param name="severity">The initial severity chosen at intake.</param>
    /// <param name="now">The current time (UTC); also used as the reported date.</param>
    /// <param name="lossDate">When the loss happened.</param>
    /// <param name="lossDescription">What happened; required.</param>
    /// <param name="lossLocation">Where the loss happened; optional.</param>
    /// <param name="causeOfLossCode">The cause-of-loss code; required.</param>
    /// <param name="estimatedLoss">The first estimate of the loss; optional, cannot be negative.</param>
    /// <param name="policeReportNumber">The police report reference, if there is one.</param>
    public static Claim Create(
        ClaimNumber claimNumber,
        Policy? policy,
        ClaimSeverity severity,
        DateTimeOffset now,
        DateTimeOffset lossDate,
        string lossDescription,
        string? lossLocation,
        string causeOfLossCode,
        Money? estimatedLoss,
        string? policeReportNumber)
    {
        if (string.IsNullOrEmpty(claimNumber.Value))
        {
            throw new ArgumentException("A claim number is required.", nameof(claimNumber));
        }

        var claim = new Claim(claimNumber, policy, severity, now);
        claim.LossEvent = LossEvent.Create(
            claim.Id, lossDate, lossDescription, lossLocation, causeOfLossCode, estimatedLoss, now, policeReportNumber);

        claim.RaiseDomainEvent(new ClaimCreated(claim.Id, claimNumber, now));
        return claim;
    }

    public Result<ClaimParty> AddParty(
        PartyRole role,
        PartyType type,
        string? firstName,
        string? lastName,
        string? companyName,
        ContactInfo contact,
        string? notes,
        DateTimeOffset now)
    {
        var created = ClaimParty.Create(Id, role, type, firstName, lastName, companyName, contact, notes);
        if (created.IsFailure)
        {
            return created;
        }

        var party = created.Value;
        _parties.Add(party);
        RaiseDomainEvent(new PartyAdded(Id, party.Id, role, now));

        // A claimant fixes the Critical "no claimant" finding (BR-C-03).
        if (role == PartyRole.Claimant)
        {
            ResolveValidationIssue(ValidationIssueCodes.NoClaimant, now);
        }

        return party;
    }

    /// <summary>
    /// Removes a party from the claim by deactivating it; the row stays for the audit trail. The last active
    /// Claimant can't be removed (spec 10.1), so a claim never loses the party BR-C-03 requires.
    /// </summary>
    public Result RemoveParty(Guid partyId, DateTimeOffset now)
    {
        var party = _parties.Find(p => p.Id == partyId && p.IsActive);
        if (party is null)
        {
            return ClaimErrors.PartyNotActive;
        }

        if (party.PartyRole == PartyRole.Claimant
            && !_parties.Exists(p => p.IsActive && p.PartyRole == PartyRole.Claimant && p.Id != partyId))
        {
            return ClaimErrors.LastClaimant;
        }

        party.Deactivate();
        RaiseDomainEvent(new PartyRemoved(Id, party.Id, party.PartyRole, now));
        return Result.Success();
    }

    public ClaimRiskObject AddRiskObject(
        AssetType assetType, string assetDescription, string? damageDescription, string? assetReference, bool isPrimary)
    {
        // Only one primary risk object per claim: a new primary demotes the old one.
        if (isPrimary)
        {
            _riskObjects.ForEach(r => r.SetPrimary(false));
        }

        var riskObject = ClaimRiskObject.Create(Id, assetType, assetDescription, damageDescription, assetReference, isPrimary);
        _riskObjects.Add(riskObject);
        return riskObject;
    }

    /// <summary>
    /// Links a policy to a claim logged without one (BR-C-06), copying its number and client name. It resolves the
    /// "no policy" Warning and checks the loss date against the policy period (BR-C-02). A linked policy can't be
    /// replaced (decisions.md B11).
    /// </summary>
    public Result LinkPolicy(Policy policy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(policy);

        if (HasPolicy)
        {
            return ClaimErrors.PolicyAlreadyLinked;
        }

        PolicyId = policy.Id;
        PolicyNumber = policy.PolicyNumber;
        ClientName = policy.ClientName;
        RaiseDomainEvent(new PolicyLinked(Id, policy.Id, policy.PolicyNumber, now));

        ResolveValidationIssue(ValidationIssueCodes.NoPolicyLinked, now);
        if (!policy.Covers(LossEvent.LossDate))
        {
            RaiseValidationIssue(
                ValidationIssueCodes.LossDateOutsidePolicyPeriod,
                ValidationSeverity.Warning,
                ValidationIssueMessages.LossDateOutsidePolicyPeriod,
                now);
        }

        return Result.Success();
    }

    /// <summary>Replaces the claim notes (spec 11.3, Overview tab). Blank text clears them; nothing changes if equal.</summary>
    public void UpdateNotes(string? notes, DateTimeOffset now)
    {
        var newNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (newNotes?.Length > NotesMaxLength)
        {
            throw new ArgumentException($"Notes can be at most {NotesMaxLength} characters.", nameof(notes));
        }

        if (string.Equals(newNotes, Notes, StringComparison.Ordinal))
        {
            return;
        }

        var oldNotes = Notes;
        Notes = newNotes;
        RaiseDomainEvent(new ClaimNotesUpdated(Id, oldNotes, newNotes, now));
    }

    /// <summary>
    /// Records that one of this claim's reserves changed. The reserve commands call it in the same
    /// transaction as the reserve change, so the claim's row version moves with it.
    /// </summary>
    public void RecordReserveChange() => ReserveVersion++;

    /// <summary>
    /// Records the state-level findings of FNOL intake (spec 5.4) as validation issues on the new Draft claim:
    /// no active claimant is Critical (BR-C-03, BR-P-01); no linked policy (BR-C-06), a loss date outside the
    /// policy period (BR-C-02) and no risk objects are Warnings. Call it after the parties and risk objects are added.
    /// Field-level errors (future loss date, short description, unknown code) never get here: they reject the
    /// request with 422 (decisions.md B4).
    /// </summary>
    /// <param name="policy">The linked policy (the same one the claim was created with), or null.</param>
    /// <param name="now">The current time (UTC); stored as the time each issue was raised.</param>
    public void RecordIntakeIssues(Policy? policy, DateTimeOffset now)
    {
        if (policy?.Id != PolicyId)
        {
            throw new ArgumentException("The policy must be the one linked to the claim.", nameof(policy));
        }

        if (!HasActiveClaimant)
        {
            RaiseValidationIssue(ValidationIssueCodes.NoClaimant, ValidationSeverity.Critical, ValidationIssueMessages.NoClaimant, now);
        }

        if (policy is null)
        {
            RaiseValidationIssue(ValidationIssueCodes.NoPolicyLinked, ValidationSeverity.Warning, ValidationIssueMessages.NoPolicyLinked, now);
        }
        else if (!policy.Covers(LossEvent.LossDate))
        {
            RaiseValidationIssue(
                ValidationIssueCodes.LossDateOutsidePolicyPeriod,
                ValidationSeverity.Warning,
                ValidationIssueMessages.LossDateOutsidePolicyPeriod,
                now);
        }

        if (_riskObjects.Count == 0)
        {
            RaiseValidationIssue(ValidationIssueCodes.NoRiskObjects, ValidationSeverity.Warning, ValidationIssueMessages.NoRiskObjects, now);
        }
    }

    /// <summary>
    /// Runs the intake checks again on the saved claim (spec 5.4, the validate call): a finding that now holds and
    /// has no issue yet is raised; an open issue whose finding no longer holds is resolved. An acknowledged or
    /// waived issue whose finding still holds is left alone, so a decision already taken isn't asked again.
    /// </summary>
    /// <param name="policy">The linked policy, or null when none is linked.</param>
    /// <param name="now">The current time (UTC).</param>
    public void RevalidateIntakeIssues(Policy? policy, DateTimeOffset now)
    {
        if (policy?.Id != PolicyId)
        {
            throw new ArgumentException("The policy must be the one linked to the claim.", nameof(policy));
        }

        Recheck(ValidationIssueCodes.NoClaimant, ValidationSeverity.Critical, ValidationIssueMessages.NoClaimant, !HasActiveClaimant, now);
        Recheck(ValidationIssueCodes.NoPolicyLinked, ValidationSeverity.Warning, ValidationIssueMessages.NoPolicyLinked, policy is null, now);
        Recheck(
            ValidationIssueCodes.LossDateOutsidePolicyPeriod,
            ValidationSeverity.Warning,
            ValidationIssueMessages.LossDateOutsidePolicyPeriod,
            policy is not null && !policy.Covers(LossEvent.LossDate),
            now);
        Recheck(ValidationIssueCodes.NoRiskObjects, ValidationSeverity.Warning, ValidationIssueMessages.NoRiskObjects, _riskObjects.Count == 0, now);
    }

    /// <summary>Records a validation issue, unless an open issue with the same code is already recorded.</summary>
    public void RaiseValidationIssue(string code, ValidationSeverity severity, string message, DateTimeOffset now)
    {
        if (_validationIssues.Exists(i => i.IsOpen && string.Equals(i.Code, code, StringComparison.Ordinal)))
        {
            return;
        }

        var issue = ClaimValidationIssue.Create(Id, code, severity, message, now);
        _validationIssues.Add(issue);
        RaiseDomainEvent(new ValidationIssueRaised(Id, issue.Id, code, severity, now));
    }

    /// <summary>
    /// Clears an open Warning (BR-C-02). A Critical issue can't be acknowledged; use
    /// <see cref="WaiveValidationIssue"/>. Role checks (Handler and above) live in the Application layer.
    /// </summary>
    /// <param name="issueId">The issue to acknowledge.</param>
    /// <param name="userId">The user who acknowledges the issue.</param>
    /// <param name="now">The current time (UTC); stored as the acknowledgement time.</param>
    public Result AcknowledgeValidationIssue(Guid issueId, Guid userId, DateTimeOffset now)
    {
        var issue = _validationIssues.Find(i => i.Id == issueId);
        if (issue is null)
        {
            return ClaimErrors.ValidationIssueNotFound;
        }

        var acknowledged = issue.Acknowledge(userId, now);
        if (acknowledged.IsFailure)
        {
            return acknowledged;
        }

        RaiseDomainEvent(new ValidationIssueAcknowledged(Id, issue.Id, issue.Code, userId, now));
        return acknowledged;
    }

    /// <summary>
    /// Overrides an open Critical issue so it no longer blocks (spec 4.2, "or all waived"). Handler and
    /// above may waive (decisions.md D8); the role check lives in the Application layer.
    /// </summary>
    /// <param name="issueId">The Critical issue to waive.</param>
    /// <param name="userId">The user who waives the issue.</param>
    /// <param name="reason">Why the issue is overridden; required, stored trimmed.</param>
    /// <param name="now">The current time (UTC); stored as the waiver time.</param>
    public Result WaiveValidationIssue(Guid issueId, Guid userId, string? reason, DateTimeOffset now)
    {
        var issue = _validationIssues.Find(i => i.Id == issueId);
        if (issue is null)
        {
            return ClaimErrors.ValidationIssueNotFound;
        }

        var waived = issue.Waive(userId, reason, now);
        if (waived.IsFailure)
        {
            return waived;
        }

        RaiseDomainEvent(new ValidationIssueWaived(Id, issue.Id, issue.Code, userId, issue.WaiveReason!, now));
        return waived;
    }

    /// <summary>Marks the open issue with this code as resolved, if there is one.</summary>
    public void ResolveValidationIssue(string code, DateTimeOffset now)
    {
        foreach (var issue in _validationIssues.Where(i => i.IsOpen && string.Equals(i.Code, code, StringComparison.Ordinal)))
        {
            issue.Resolve(now);
        }
    }

    private void Recheck(string code, ValidationSeverity severity, string message, bool findingHolds, DateTimeOffset now)
    {
        if (!findingHolds)
        {
            ResolveValidationIssue(code, now);
            return;
        }

        var alreadyRecorded = _validationIssues.Exists(i =>
            i.Status != ValidationIssueStatus.Resolved && string.Equals(i.Code, code, StringComparison.Ordinal));
        if (!alreadyRecorded)
        {
            RaiseValidationIssue(code, severity, message, now);
        }
    }
}
