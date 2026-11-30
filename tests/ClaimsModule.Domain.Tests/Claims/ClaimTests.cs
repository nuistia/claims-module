using System.Globalization;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Claims.Events;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Common.Enums;
using ClaimsModule.Domain.ReferenceData;

namespace ClaimsModule.Domain.Tests.Claims;

public class ClaimTests
{
    #region Create tests

    // Spec 4.1: Draft is entered automatically when the claim is first saved.
    [Fact]
    public void Create_NewClaim_StartsInDraft()
    {
        var claim = TestData.NewClaim();

        Assert.Equal(ClaimStatus.Draft, claim.Status);
    }

    // Spec 9.1 ReportedDate: when the FNOL was received. Spec 9.2 ReportDate: when the claim was formally reported.
    [Fact]
    public void Create_SetsReportedDateAndLossReportDateToNow()
    {
        var claim = TestData.NewClaim();

        Assert.Equal(TestData.Now, claim.ReportedDate);
        Assert.Equal(TestData.Now, claim.LossEvent.ReportDate);
    }

    // Spec 5.2 step 1 / 9.1: a claim can be created without a policy (PolicyId = null).
    [Fact]
    public void Create_WithoutPolicy_HasNoPolicyLink()
    {
        var claim = TestData.NewClaim(policy: null);

        Assert.Null(claim.PolicyId);
        Assert.Null(claim.PolicyNumber);
        Assert.Null(claim.ClientName);
        Assert.False(claim.HasPolicy);
    }

    // Spec 9.1: PolicyNumber and ClientName are denormalised from the linked policy.
    [Fact]
    public void Create_WithPolicy_LinksPolicyAndCopiesNumberAndClientName()
    {
        var policy = TestData.MeridianPolicy();

        var claim = TestData.NewClaim(policy);

        Assert.Equal(policy.Id, claim.PolicyId);
        Assert.Equal("POL-2024-001001", claim.PolicyNumber);
        Assert.Equal("Meridian Transport LLC", claim.ClientName);
        Assert.True(claim.HasPolicy);
    }

    // BR-C-04: the claim keeps the generated claim number.
    [Fact]
    public void Create_KeepsClaimNumber()
    {
        var claim = TestData.NewClaim();

        Assert.Equal("CLM-2026-0000142", claim.ClaimNumber.Value);
    }

    // BR-A-02 / spec 14.1 CLAIM_CREATED: creating a claim is an audited event.
    [Fact]
    public void Create_RaisesClaimCreatedEvent()
    {
        var claim = TestData.NewClaim();

        var created = Assert.IsType<ClaimCreated>(Assert.Single(claim.DomainEvents));
        Assert.Equal(claim.Id, created.ClaimId);
        Assert.Equal(claim.ClaimNumber, created.ClaimNumber);
        Assert.Equal(TestData.Now, created.OccurredAt);
    }

    // Spec 9.2: one loss event per claim, linked by ClaimId, holding the intake details.
    [Fact]
    public void Create_CreatesLinkedLossEventWithIntakeDetails()
    {
        var claim = TestData.NewClaim();

        Assert.Equal(claim.Id, claim.LossEvent.ClaimId);
        Assert.Equal(TestData.Now.AddDays(-2), claim.LossEvent.LossDate);
        Assert.Equal(TestData.ValidLossDescription, claim.LossEvent.LossDescription);
        Assert.Equal("12 Harbor Road", claim.LossEvent.LossLocation);
        Assert.Equal(TestData.FireCode, claim.LossEvent.CauseOfLossCode);
    }

    // Spec 9.2: EstimatedLossAmount is optional.
    [Fact]
    public void Create_WithoutEstimatedLoss_LeavesEstimateEmpty()
    {
        var claim = TestData.NewClaim(estimatedLoss: null);

        Assert.Null(claim.LossEvent.EstimatedLoss);
        Assert.Null(claim.LossEvent.EstimatedLossAmount);
        Assert.Null(claim.LossEvent.EstimatedLossCurrency);
    }

    // Spec 9.2 + 15.1 DECIMAL(19,4): boundary 0, smallest step 0.0001, a random value, the largest DECIMAL(19,4).
    [Theory]
    [InlineData("0")]
    [InlineData("0.0001")]
    [InlineData("48250.75")]
    [InlineData("999999999999999.9999")]
    public void Create_WithNonNegativeEstimatedLoss_StoresAmountAndCurrency(string amount)
    {
        var value = decimal.Parse(amount, CultureInfo.InvariantCulture);

        var claim = TestData.NewClaim(estimatedLoss: Money.Usd(value));

        Assert.Equal(value, claim.LossEvent.EstimatedLossAmount);
        Assert.Equal("USD", claim.LossEvent.EstimatedLossCurrency);
    }

    // Spec 9.2: an estimated loss is a dollar estimate of the loss, so it can't be negative.
    // Boundary just below 0, a random small and a random large negative value.
    [Theory]
    [InlineData("-0.0001")]
    [InlineData("-1")]
    [InlineData("-50000")]
    public void Create_WithNegativeEstimatedLoss_Throws(string amount)
    {
        var value = decimal.Parse(amount, CultureInfo.InvariantCulture);

        Assert.Throws<ArgumentOutOfRangeException>(() => TestData.NewClaim(estimatedLoss: Money.Usd(value)));
    }

    // BR-C-03: a new claim has no claimant until one is added.
    [Fact]
    public void Create_NewClaim_HasNoActiveClaimant()
    {
        var claim = TestData.NewClaim();

        Assert.False(claim.HasActiveClaimant);
        Assert.Empty(claim.Parties);
    }

    // BR-R-05: the $10M override flag is off until a Manager sets it. A2/T1: no reserve changes yet.
    [Fact]
    public void Create_NewClaim_HasNoReserveLimitOverrideAndNoReserveChanges()
    {
        var claim = TestData.NewClaim();

        Assert.False(claim.ReserveLimitOverride);
        Assert.Equal(0, claim.ReserveVersion);
    }

    // BR-C-04: a claim always has a generated number.
    [Fact]
    public void Create_WithDefaultClaimNumber_Throws()
    {
        Assert.Throws<ArgumentException>(() => Claim.Create(
            default, null, ClaimSeverity.Standard, TestData.Now, TestData.Now, TestData.ValidLossDescription, null, TestData.FireCode, null, null));
    }

    // Spec 9.2: LossDescription and CauseOfLossCode are NOT NULL.
    // (Length >= 20 and active code, BR-C-07 / BR-C-05, are checked by the command validator, decision B4.)
    [Theory]
    [InlineData("", TestData.FireCode)]
    [InlineData("   ", TestData.FireCode)]
    [InlineData(TestData.ValidLossDescription, "")]
    [InlineData(TestData.ValidLossDescription, "  ")]
    public void Create_WithBlankDescriptionOrCauseCode_Throws(string description, string causeCode)
    {
        Assert.ThrowsAny<ArgumentException>(() => Claim.Create(
            TestData.ClaimNumber142, null, ClaimSeverity.Standard, TestData.Now, TestData.Now, description, null, causeCode, null, null));
    }

    #endregion

    #region AddParty tests

    // BR-P-02: Claimant, Insured, ThirdParty, Witness and Attorney are all supported.
    [Theory]
    [InlineData(PartyRole.Claimant)]
    [InlineData(PartyRole.Insured)]
    [InlineData(PartyRole.ThirdParty)]
    [InlineData(PartyRole.Witness)]
    [InlineData(PartyRole.Attorney)]
    public void AddParty_WithSupportedRole_AddsActiveParty(PartyRole role)
    {
        var claim = TestData.NewClaim();

        var result = claim.AddParty(role, PartyType.Person, "Jane", "Doe", null, ContactInfo.None, null, TestData.Now);

        Assert.True(result.IsSuccess);
        var party = Assert.Single(claim.Parties);
        Assert.Equal(role, party.PartyRole);
        Assert.True(party.IsActive);
        Assert.Equal(claim.Id, party.ClaimId);
    }

    // BR-P-02: a claim may have several parties with the same role, for example multiple claimants.
    [Fact]
    public void AddParty_TwoClaimants_BothAdded()
    {
        var claim = TestData.NewClaim();

        TestData.AddPerson(claim, PartyRole.Claimant, "Jane", "Doe");
        TestData.AddPerson(claim, PartyRole.Claimant, "John", "Roe");

        Assert.Equal(2, claim.Parties.Count(p => p.PartyRole == PartyRole.Claimant));
    }

    // BR-C-03 / BR-P-01: adding a Claimant satisfies "at least one Claimant".
    [Fact]
    public void AddParty_Claimant_ClaimHasActiveClaimant()
    {
        var claim = TestData.NewClaim();

        TestData.AddPerson(claim, PartyRole.Claimant);

        Assert.True(claim.HasActiveClaimant);
    }

    // BR-C-03 / BR-P-01: only the Claimant role counts as a claimant.
    [Theory]
    [InlineData(PartyRole.Insured)]
    [InlineData(PartyRole.ThirdParty)]
    [InlineData(PartyRole.Witness)]
    [InlineData(PartyRole.Attorney)]
    public void AddParty_NonClaimantRole_DoesNotCountAsClaimant(PartyRole role)
    {
        var claim = TestData.NewClaim();

        TestData.AddPerson(claim, role);

        Assert.False(claim.HasActiveClaimant);
    }

    // Spec 9.3: FirstName and LastName are for person parties.
    [Theory]
    [InlineData(null, "Doe")]
    [InlineData("Jane", null)]
    [InlineData("", "Doe")]
    [InlineData("Jane", "   ")]
    public void AddParty_PersonWithoutFullName_FailsWithPersonNameRequired(string? firstName, string? lastName)
    {
        var claim = TestData.NewClaim();
        claim.ClearDomainEvents();

        var result = claim.AddParty(PartyRole.Claimant, PartyType.Person, firstName, lastName, null, ContactInfo.None, null, TestData.Now);

        Assert.True(result.IsFailure);
        Assert.Equal(ClaimErrors.PersonNameRequired, result.Error);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Empty(claim.Parties);
        Assert.Empty(claim.DomainEvents);
    }

    // Spec 9.3: CompanyName is for company parties.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AddParty_CompanyWithoutName_FailsWithCompanyNameRequired(string? companyName)
    {
        var claim = TestData.NewClaim();

        var result = claim.AddParty(PartyRole.ThirdParty, PartyType.Company, null, null, companyName, ContactInfo.None, null, TestData.Now);

        Assert.True(result.IsFailure);
        Assert.Equal(ClaimErrors.CompanyNameRequired, result.Error);
        Assert.Empty(claim.Parties);
    }

    // Spec 9.3: a company party keeps only the company name; person names don't apply.
    [Fact]
    public void AddParty_Company_StoresOnlyCompanyName()
    {
        var claim = TestData.NewClaim();

        var party = claim.AddParty(PartyRole.ThirdParty, PartyType.Company, "Jane", "Doe", " Stanton Medical Group ", ContactInfo.None, null, TestData.Now).Value;

        Assert.Equal("Stanton Medical Group", party.CompanyName);
        Assert.Null(party.FirstName);
        Assert.Null(party.LastName);
    }

    // Spec 9.3: a person party keeps only first and last name; a company name doesn't apply.
    [Fact]
    public void AddParty_Person_StoresOnlyPersonNames()
    {
        var claim = TestData.NewClaim();

        var party = claim.AddParty(PartyRole.Witness, PartyType.Person, " Jane ", " Doe ", "Ignored Inc", ContactInfo.None, null, TestData.Now).Value;

        Assert.Equal("Jane", party.FirstName);
        Assert.Equal("Doe", party.LastName);
        Assert.Null(party.CompanyName);
    }

    // Spec 9.3: Email and Phone are stored as contact details.
    [Fact]
    public void AddParty_WithContactDetails_StoresThem()
    {
        var claim = TestData.NewClaim();

        var party = claim.AddParty(
            PartyRole.Claimant, PartyType.Person, "Jane", "Doe", null, new ContactInfo("jane@example.com", "+1 555 0100"), "Prefers email", TestData.Now).Value;

        Assert.Equal("jane@example.com", party.Contact.Email);
        Assert.Equal("+1 555 0100", party.Contact.Phone);
        Assert.Equal("Prefers email", party.Notes);
    }

    // BR-A-02 / spec 14.1 PARTY_ADDED.
    [Fact]
    public void AddParty_Succeeds_RaisesPartyAddedEvent()
    {
        var claim = TestData.NewClaim();
        claim.ClearDomainEvents();

        var party = TestData.AddPerson(claim, PartyRole.Claimant);

        var added = Assert.IsType<PartyAdded>(Assert.Single(claim.DomainEvents));
        Assert.Equal(claim.Id, added.ClaimId);
        Assert.Equal(party.Id, added.PartyId);
        Assert.Equal(PartyRole.Claimant, added.PartyRole);
    }

    #endregion

    #region RemoveParty tests

    // Spec 9.3 IsActive "soft remove from claim": the party is deactivated, not deleted.
    [Fact]
    public void RemoveParty_ActiveParty_DeactivatesAndKeepsRow()
    {
        var claim = TestData.NewClaim();
        var party = TestData.AddPerson(claim, PartyRole.Witness);

        var result = claim.RemoveParty(party.Id, TestData.Now);

        Assert.True(result.IsSuccess);
        Assert.False(party.IsActive);
        Assert.Single(claim.Parties);
    }

    // BR-A-02 / spec 14.1 PARTY_REMOVED.
    [Fact]
    public void RemoveParty_ActiveParty_RaisesPartyRemovedEvent()
    {
        var claim = TestData.NewClaim();
        var party = TestData.AddPerson(claim, PartyRole.Witness);
        claim.ClearDomainEvents();

        claim.RemoveParty(party.Id, TestData.Now);

        var removed = Assert.IsType<PartyRemoved>(Assert.Single(claim.DomainEvents));
        Assert.Equal(party.Id, removed.PartyId);
        Assert.Equal(PartyRole.Witness, removed.PartyRole);
    }

    // BR-C-03: removing the only claimant leaves the claim without one.
    [Fact]
    public void RemoveParty_OnlyClaimant_ClaimHasNoActiveClaimant()
    {
        var claim = TestData.NewClaim();
        var claimant = TestData.AddPerson(claim, PartyRole.Claimant);

        claim.RemoveParty(claimant.Id, TestData.Now);

        Assert.False(claim.HasActiveClaimant);
    }

    // BR-C-03 / BR-P-02: with two claimants, removing one still leaves a claimant.
    [Fact]
    public void RemoveParty_OneOfTwoClaimants_ClaimStillHasActiveClaimant()
    {
        var claim = TestData.NewClaim();
        var first = TestData.AddPerson(claim, PartyRole.Claimant, "Jane", "Doe");
        TestData.AddPerson(claim, PartyRole.Claimant, "John", "Roe");

        claim.RemoveParty(first.Id, TestData.Now);

        Assert.True(claim.HasActiveClaimant);
    }

    [Fact]
    public void RemoveParty_UnknownParty_FailsWithPartyNotActive()
    {
        var claim = TestData.NewClaim();

        var result = claim.RemoveParty(Guid.NewGuid(), TestData.Now);

        Assert.True(result.IsFailure);
        Assert.Equal(ClaimErrors.PartyNotActive, result.Error);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    // BR-A-02: a party is removed once, so only one PARTY_REMOVED entry is written.
    [Fact]
    public void RemoveParty_AlreadyRemovedParty_FailsAndRaisesNoEvent()
    {
        var claim = TestData.NewClaim();
        var party = TestData.AddPerson(claim, PartyRole.Witness);
        claim.RemoveParty(party.Id, TestData.Now);
        claim.ClearDomainEvents();

        var result = claim.RemoveParty(party.Id, TestData.Now);

        Assert.Equal(ClaimErrors.PartyNotActive, result.Error);
        Assert.Empty(claim.DomainEvents);
    }

    #endregion

    #region AddRiskObject tests

    // Spec 5.2 step 2: Vehicle, Property, Person, Equipment and Other are supported.
    [Theory]
    [InlineData(AssetType.Vehicle)]
    [InlineData(AssetType.Property)]
    [InlineData(AssetType.Person)]
    [InlineData(AssetType.Equipment)]
    [InlineData(AssetType.Other)]
    public void AddRiskObject_WithSupportedAssetType_AddsIt(AssetType assetType)
    {
        var claim = TestData.NewClaim();

        var riskObject = claim.AddRiskObject(assetType, "Delivery van", "Front bumper crushed", "VIN 1FTFW1E50MFA00001", isPrimary: true);

        Assert.Equal(assetType, Assert.Single(claim.RiskObjects).AssetType);
        Assert.Equal(claim.Id, riskObject.ClaimId);
    }

    // Spec 9.4 IsPrimary: "the" primary risk object, so a new primary replaces the old one (our reading).
    [Fact]
    public void AddRiskObject_SecondPrimary_DemotesFirst()
    {
        var claim = TestData.NewClaim();
        var first = claim.AddRiskObject(AssetType.Vehicle, "Delivery van", null, null, isPrimary: true);

        var second = claim.AddRiskObject(AssetType.Property, "Warehouse door", null, null, isPrimary: true);

        Assert.False(first.IsPrimary);
        Assert.True(second.IsPrimary);
        Assert.Single(claim.RiskObjects, r => r.IsPrimary);
    }

    [Fact]
    public void AddRiskObject_NonPrimary_KeepsExistingPrimary()
    {
        var claim = TestData.NewClaim();
        var primary = claim.AddRiskObject(AssetType.Vehicle, "Delivery van", null, null, isPrimary: true);

        claim.AddRiskObject(AssetType.Other, "Cargo crates", null, null, isPrimary: false);

        Assert.True(primary.IsPrimary);
    }

    // Spec 9.4: AssetDescription is required.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AddRiskObject_BlankDescription_Throws(string description)
    {
        var claim = TestData.NewClaim();

        Assert.ThrowsAny<ArgumentException>(() => claim.AddRiskObject(AssetType.Vehicle, description, null, null, false));
    }

    // Spec 9.4: DamageDescription and AssetReference are optional.
    [Fact]
    public void AddRiskObject_BlankOptionalFields_StoredAsNull()
    {
        var claim = TestData.NewClaim();

        var riskObject = claim.AddRiskObject(AssetType.Equipment, "Generator", "  ", "", false);

        Assert.Null(riskObject.DamageDescription);
        Assert.Null(riskObject.AssetReference);
    }

    #endregion

    #region RaiseValidationIssue tests

    // Spec 5.4: issues are Critical or Warning, and start unresolved.
    [Theory]
    [InlineData(ValidationSeverity.Warning)]
    [InlineData(ValidationSeverity.Critical)]
    public void RaiseValidationIssue_StoresOpenIssueWithSeverity(ValidationSeverity severity)
    {
        var claim = TestData.NewClaim();

        claim.RaiseValidationIssue(ValidationIssueCodes.NoClaimant, severity, "At least one Claimant party is required to open a claim.", TestData.Now);

        var issue = Assert.Single(claim.ValidationIssues);
        Assert.Equal(severity, issue.Severity);
        Assert.Equal(ValidationIssueStatus.Open, issue.Status);
        Assert.Equal(TestData.Now, issue.RaisedAt);
    }

    // One open issue per rule: re-running validation doesn't duplicate it.
    [Fact]
    public void RaiseValidationIssue_SameCodeWhileOpen_IsNotDuplicated()
    {
        var claim = TestData.NewClaim();

        claim.RaiseValidationIssue(ValidationIssueCodes.NoPolicyLinked, ValidationSeverity.Warning, "No policy linked.", TestData.Now);
        claim.RaiseValidationIssue(ValidationIssueCodes.NoPolicyLinked, ValidationSeverity.Warning, "No policy linked.", TestData.Now);

        Assert.Single(claim.ValidationIssues);
    }

    // A rule that breaks again after being resolved gets a new issue.
    [Fact]
    public void RaiseValidationIssue_SameCodeAfterResolved_RaisesNewIssue()
    {
        var claim = TestData.NewClaim();
        claim.RaiseValidationIssue(ValidationIssueCodes.NoClaimant, ValidationSeverity.Critical, "No claimant.", TestData.Now);
        claim.ResolveValidationIssue(ValidationIssueCodes.NoClaimant, TestData.Now);

        claim.RaiseValidationIssue(ValidationIssueCodes.NoClaimant, ValidationSeverity.Critical, "No claimant.", TestData.Now);

        Assert.Equal(2, claim.ValidationIssues.Count);
        Assert.Single(claim.ValidationIssues, i => i.IsOpen);
    }

    // Spec 14.1 VALIDATION_ISSUE_ADDED.
    [Fact]
    public void RaiseValidationIssue_RaisesValidationIssueRaisedEvent()
    {
        var claim = TestData.NewClaim();
        claim.ClearDomainEvents();

        claim.RaiseValidationIssue(ValidationIssueCodes.NoClaimant, ValidationSeverity.Critical, "No claimant.", TestData.Now);

        var raised = Assert.IsType<ValidationIssueRaised>(Assert.Single(claim.DomainEvents));
        Assert.Equal(ValidationIssueCodes.NoClaimant, raised.Code);
        Assert.Equal(ValidationSeverity.Critical, raised.Severity);
    }

    #endregion

    #region AcknowledgeValidationIssue tests

    // BR-C-02: a Warning must be "cleared or acknowledged" before Open, so a Warning can be acknowledged.
    [Fact]
    public void AcknowledgeValidationIssue_OpenWarning_IsAcknowledgedWithUserAndTime()
    {
        var claim = TestData.NewClaim(TestData.ArchivedPolicy());
        claim.RaiseValidationIssue(
            ValidationIssueCodes.LossDateOutsidePolicyPeriod, ValidationSeverity.Warning, "Loss date is outside the policy effective period.", TestData.Now);
        var issue = Assert.Single(claim.ValidationIssues);

        var result = claim.AcknowledgeValidationIssue(issue.Id, TestData.HandlerId, TestData.Now.AddMinutes(5));

        Assert.True(result.IsSuccess);
        Assert.Equal(ValidationIssueStatus.Acknowledged, issue.Status);
        Assert.Equal(TestData.HandlerId, issue.AcknowledgedByUserId);
        Assert.Equal(TestData.Now.AddMinutes(5), issue.AcknowledgedAt);
        Assert.False(issue.IsOpen);
    }

    // D8: a Critical issue is waived with a reason, never just acknowledged, so the audit trail shows the override.
    [Fact]
    public void AcknowledgeValidationIssue_CriticalIssue_FailsWithMustBeWaived()
    {
        var claim = TestData.NewClaim();
        claim.RaiseValidationIssue(ValidationIssueCodes.NoClaimant, ValidationSeverity.Critical, "No claimant.", TestData.Now);
        var issue = Assert.Single(claim.ValidationIssues);

        var result = claim.AcknowledgeValidationIssue(issue.Id, TestData.HandlerId, TestData.Now);

        Assert.Equal(ClaimErrors.CriticalIssueMustBeWaived, result.Error);
        Assert.Equal(ErrorType.BusinessRule, result.Error.Type);
        Assert.Equal(ValidationIssueStatus.Open, issue.Status);
    }

    [Fact]
    public void AcknowledgeValidationIssue_AlreadyAcknowledged_FailsWithNotOpen()
    {
        var claim = TestData.NewClaim();
        claim.RaiseValidationIssue(ValidationIssueCodes.NoRiskObjects, ValidationSeverity.Warning, "No risk objects linked.", TestData.Now);
        var issue = Assert.Single(claim.ValidationIssues);
        claim.AcknowledgeValidationIssue(issue.Id, TestData.HandlerId, TestData.Now);

        var result = claim.AcknowledgeValidationIssue(issue.Id, TestData.SupervisorId, TestData.Now.AddHours(1));

        Assert.Equal(ClaimErrors.ValidationIssueNotOpen, result.Error);
        Assert.Equal(TestData.HandlerId, issue.AcknowledgedByUserId);
    }

    [Fact]
    public void AcknowledgeValidationIssue_ResolvedWarning_FailsWithNotOpen()
    {
        var claim = TestData.NewClaim();
        claim.RaiseValidationIssue(ValidationIssueCodes.NoPolicyLinked, ValidationSeverity.Warning, "No policy linked.", TestData.Now);
        var issue = Assert.Single(claim.ValidationIssues);
        claim.ResolveValidationIssue(ValidationIssueCodes.NoPolicyLinked, TestData.Now);

        var result = claim.AcknowledgeValidationIssue(issue.Id, TestData.HandlerId, TestData.Now);

        Assert.Equal(ClaimErrors.ValidationIssueNotOpen, result.Error);
    }

    [Fact]
    public void AcknowledgeValidationIssue_UnknownIssue_FailsWithNotFound()
    {
        var claim = TestData.NewClaim();

        var result = claim.AcknowledgeValidationIssue(Guid.NewGuid(), TestData.HandlerId, TestData.Now);

        Assert.Equal(ClaimErrors.ValidationIssueNotFound, result.Error);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    #endregion

    #region WaiveValidationIssue tests

    // Spec 4.2: Draft → Open needs no Critical issues "(or all waived)"; D8: a waiver records who, when and why.
    [Fact]
    public void WaiveValidationIssue_OpenCritical_IsWaivedWithUserTimeAndReason()
    {
        var claim = TestData.NewClaim();
        var issue = RaiseNoClaimantIssue(claim);

        var result = claim.WaiveValidationIssue(issue.Id, TestData.HandlerId, "Claimant details follow by post.", TestData.Now.AddMinutes(5));

        Assert.True(result.IsSuccess);
        Assert.Equal(ValidationIssueStatus.Waived, issue.Status);
        Assert.Equal(TestData.HandlerId, issue.WaivedByUserId);
        Assert.Equal(TestData.Now.AddMinutes(5), issue.WaivedAt);
        Assert.Equal("Claimant details follow by post.", issue.WaiveReason);
        Assert.False(issue.IsOpen);
    }

    // D8: a waiver is an override, so it gets its own audit event.
    [Fact]
    public void WaiveValidationIssue_OpenCritical_RaisesValidationIssueWaivedEvent()
    {
        var claim = TestData.NewClaim();
        var issue = RaiseNoClaimantIssue(claim);
        claim.ClearDomainEvents();

        claim.WaiveValidationIssue(issue.Id, TestData.HandlerId, "Claimant details follow by post.", TestData.Now);

        var waived = Assert.IsType<ValidationIssueWaived>(Assert.Single(claim.DomainEvents));
        Assert.Equal(claim.Id, waived.ClaimId);
        Assert.Equal(issue.Id, waived.IssueId);
        Assert.Equal(ValidationIssueCodes.NoClaimant, waived.Code);
        Assert.Equal(TestData.HandlerId, waived.UserId);
        Assert.Equal("Claimant details follow by post.", waived.Reason);
        Assert.Equal(TestData.Now, waived.OccurredAt);
    }

    // BR-C-02: a Warning is acknowledged, not waived.
    [Fact]
    public void WaiveValidationIssue_Warning_FailsWithWarningCannotBeWaived()
    {
        var claim = TestData.NewClaim();
        claim.RaiseValidationIssue(ValidationIssueCodes.NoPolicyLinked, ValidationSeverity.Warning, "No policy linked.", TestData.Now);
        var issue = Assert.Single(claim.ValidationIssues);
        claim.ClearDomainEvents();

        var result = claim.WaiveValidationIssue(issue.Id, TestData.HandlerId, "Not needed.", TestData.Now);

        Assert.Equal(ClaimErrors.WarningCannotBeWaived, result.Error);
        Assert.Equal(ValidationIssueStatus.Open, issue.Status);
        Assert.Empty(claim.DomainEvents);
    }

    // D8: the reason is required, so a waiver can always be explained.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void WaiveValidationIssue_BlankReason_FailsWithReasonRequired(string? reason)
    {
        var claim = TestData.NewClaim();
        var issue = RaiseNoClaimantIssue(claim);
        claim.ClearDomainEvents();

        var result = claim.WaiveValidationIssue(issue.Id, TestData.HandlerId, reason, TestData.Now);

        Assert.Equal(ClaimErrors.WaiveReasonRequired, result.Error);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal(ValidationIssueStatus.Open, issue.Status);
        Assert.Empty(claim.DomainEvents);
    }

    // D8: only an open issue can be waived; the first waiver is kept.
    [Fact]
    public void WaiveValidationIssue_AlreadyWaived_FailsWithNotOpen()
    {
        var claim = TestData.NewClaim();
        var issue = RaiseNoClaimantIssue(claim);
        claim.WaiveValidationIssue(issue.Id, TestData.HandlerId, "First reason.", TestData.Now);

        var result = claim.WaiveValidationIssue(issue.Id, TestData.SupervisorId, "Second reason.", TestData.Now.AddHours(1));

        Assert.Equal(ClaimErrors.ValidationIssueNotOpen, result.Error);
        Assert.Equal(TestData.HandlerId, issue.WaivedByUserId);
        Assert.Equal("First reason.", issue.WaiveReason);
    }

    // Spec 4.2: a resolved issue no longer blocks, so there is nothing to waive.
    [Fact]
    public void WaiveValidationIssue_ResolvedCritical_FailsWithNotOpen()
    {
        var claim = TestData.NewClaim();
        var issue = RaiseNoClaimantIssue(claim);
        claim.ResolveValidationIssue(ValidationIssueCodes.NoClaimant, TestData.Now);

        var result = claim.WaiveValidationIssue(issue.Id, TestData.HandlerId, "Too late.", TestData.Now);

        Assert.Equal(ClaimErrors.ValidationIssueNotOpen, result.Error);
        Assert.Equal(ValidationIssueStatus.Resolved, issue.Status);
    }

    [Fact]
    public void WaiveValidationIssue_UnknownIssue_FailsWithNotFound()
    {
        var claim = TestData.NewClaim();

        var result = claim.WaiveValidationIssue(Guid.NewGuid(), TestData.HandlerId, "Any reason.", TestData.Now);

        Assert.Equal(ClaimErrors.ValidationIssueNotFound, result.Error);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    // D8: the reason is stored trimmed, the same way the audit entry shows it.
    [Fact]
    public void WaiveValidationIssue_ReasonWithSpaces_IsTrimmed()
    {
        var claim = TestData.NewClaim();
        var issue = RaiseNoClaimantIssue(claim);

        claim.WaiveValidationIssue(issue.Id, TestData.HandlerId, "  Claimant details follow by post.  ", TestData.Now);

        Assert.Equal("Claimant details follow by post.", issue.WaiveReason);
    }

    private static ClaimValidationIssue RaiseNoClaimantIssue(Claim claim)
    {
        claim.RaiseValidationIssue(ValidationIssueCodes.NoClaimant, ValidationSeverity.Critical, "No claimant.", TestData.Now);
        return Assert.Single(claim.ValidationIssues);
    }

    #endregion

    #region ResolveValidationIssue tests

    // BR-C-03: once a Claimant is added, the "no claimant" issue is resolved.
    [Fact]
    public void ResolveValidationIssue_OpenIssue_IsResolvedWithTime()
    {
        var claim = TestData.NewClaim();
        claim.RaiseValidationIssue(ValidationIssueCodes.NoClaimant, ValidationSeverity.Critical, "No claimant.", TestData.Now);
        TestData.AddPerson(claim, PartyRole.Claimant);

        claim.ResolveValidationIssue(ValidationIssueCodes.NoClaimant, TestData.Now.AddMinutes(1));

        var issue = Assert.Single(claim.ValidationIssues);
        Assert.Equal(ValidationIssueStatus.Resolved, issue.Status);
        Assert.Equal(TestData.Now.AddMinutes(1), issue.ResolvedAt);
    }

    // CC-02: only the matching issue is resolved; other unresolved Critical issues still block.
    [Fact]
    public void ResolveValidationIssue_OtherCode_LeavesIssueOpen()
    {
        var claim = TestData.NewClaim();
        claim.RaiseValidationIssue(ValidationIssueCodes.NoClaimant, ValidationSeverity.Critical, "No claimant.", TestData.Now);

        claim.ResolveValidationIssue(ValidationIssueCodes.NoPolicyLinked, TestData.Now);

        Assert.True(Assert.Single(claim.ValidationIssues).IsOpen);
    }

    // An acknowledged warning keeps its acknowledgement (who and when) for the record.
    [Fact]
    public void ResolveValidationIssue_AcknowledgedWarning_StaysAcknowledged()
    {
        var claim = TestData.NewClaim();
        claim.RaiseValidationIssue(ValidationIssueCodes.NoPolicyLinked, ValidationSeverity.Warning, "No policy linked.", TestData.Now);
        var issue = Assert.Single(claim.ValidationIssues);
        claim.AcknowledgeValidationIssue(issue.Id, TestData.HandlerId, TestData.Now);

        claim.ResolveValidationIssue(ValidationIssueCodes.NoPolicyLinked, TestData.Now);

        Assert.Equal(ValidationIssueStatus.Acknowledged, issue.Status);
    }

    #endregion

    #region RecordReserveChange tests

    // Decision T1 / A2: every reserve change bumps ReserveVersion, so the claim's row version moves with it.
    [Fact]
    public void RecordReserveChange_Once_IncrementsReserveVersion()
    {
        var claim = TestData.NewClaim();

        claim.RecordReserveChange();

        Assert.Equal(1, claim.ReserveVersion);
    }

    [Fact]
    public void RecordReserveChange_ThreeTimes_ReserveVersionIsThree()
    {
        var claim = TestData.NewClaim();

        claim.RecordReserveChange();
        claim.RecordReserveChange();
        claim.RecordReserveChange();

        Assert.Equal(3, claim.ReserveVersion);
    }

    #endregion

    #region RecordIntakeIssues tests

    // Spec 5.4: a complete intake (claimant, covering policy, risk object) records no issue.
    [Fact]
    public void RecordIntakeIssues_CompleteIntake_RecordsNoIssue()
    {
        var policy = TestData.MeridianPolicy();
        var claim = CompleteClaim(policy);

        claim.RecordIntakeIssues(policy, TestData.Now);

        Assert.Empty(claim.ValidationIssues);
    }

    // BR-C-03, BR-P-01: no claimant is a Critical issue, with the spec 8 message.
    [Fact]
    public void RecordIntakeIssues_NoParties_RecordsCriticalNoClaimant()
    {
        var policy = TestData.MeridianPolicy();
        var claim = TestData.NewClaim(policy);
        AddRiskObject(claim);

        claim.RecordIntakeIssues(policy, TestData.Now);

        var issue = Assert.Single(claim.ValidationIssues);
        Assert.Equal(ValidationIssueCodes.NoClaimant, issue.Code);
        Assert.Equal(ValidationSeverity.Critical, issue.Severity);
        Assert.Equal("At least one Claimant party is required to open a claim.", issue.Message);
        Assert.Equal(TestData.Now, issue.RaisedAt);
        Assert.True(issue.IsOpen);
    }

    // BR-C-03: only an active party with role Claimant counts.
    [Theory]
    [InlineData(PartyRole.Insured)]
    [InlineData(PartyRole.ThirdParty)]
    [InlineData(PartyRole.Witness)]
    [InlineData(PartyRole.Attorney)]
    public void RecordIntakeIssues_OnlyNonClaimantParties_RecordsNoClaimant(PartyRole role)
    {
        var policy = TestData.MeridianPolicy();
        var claim = TestData.NewClaim(policy);
        claim.AddParty(role, PartyType.Person, "Jane", "Doe", null, ContactInfo.None, null, TestData.Now);
        AddRiskObject(claim);

        claim.RecordIntakeIssues(policy, TestData.Now);

        Assert.Equal(ValidationIssueCodes.NoClaimant, Assert.Single(claim.ValidationIssues).Code);
    }

    [Fact]
    public void RecordIntakeIssues_RemovedClaimant_RecordsNoClaimant()
    {
        var policy = TestData.MeridianPolicy();
        var claim = CompleteClaim(policy);
        claim.RemoveParty(claim.Parties.Single().Id, TestData.Now);

        claim.RecordIntakeIssues(policy, TestData.Now);

        Assert.Contains(claim.ValidationIssues, i => i.Code == ValidationIssueCodes.NoClaimant);
    }

    // BR-C-06: no policy is a Warning; without a policy there is no period to check (BR-C-02).
    [Fact]
    public void RecordIntakeIssues_NoPolicy_RecordsOnlyNoPolicyWarning()
    {
        var claim = CompleteClaim(policy: null);

        claim.RecordIntakeIssues(policy: null, TestData.Now);

        var issue = Assert.Single(claim.ValidationIssues);
        Assert.Equal(ValidationIssueCodes.NoPolicyLinked, issue.Code);
        Assert.Equal(ValidationSeverity.Warning, issue.Severity);
        Assert.Equal("No policy linked. Policy must be associated before reserves can be set.", issue.Message);
    }

    // BR-C-02 over every spec 5.5 policy, with the test loss date 2026-06-13: only Harborview (ended 2026-05-31)
    // and Archived Corp (ended 2021-12-31) don't cover it.
    [Theory]
    [InlineData("POL-2024-001001", false)]
    [InlineData("POL-2024-001002", true)]
    [InlineData("POL-2025-002001", false)]
    [InlineData("POL-2025-002002", false)]
    [InlineData("POL-2023-000099", true)]
    public void RecordIntakeIssues_SpecPolicy_RecordsOutsidePeriodWarningOnlyWhenNotCovered(string policyNumber, bool expectWarning)
    {
        var policy = TestData.SpecPolicy(policyNumber);
        var claim = CompleteClaim(policy);

        claim.RecordIntakeIssues(policy, TestData.Now);

        if (expectWarning)
        {
            var issue = Assert.Single(claim.ValidationIssues);
            Assert.Equal(ValidationIssueCodes.LossDateOutsidePolicyPeriod, issue.Code);
            Assert.Equal(ValidationSeverity.Warning, issue.Severity);
            Assert.Equal("Loss date is outside the policy effective period.", issue.Message);
        }
        else
        {
            Assert.Empty(claim.ValidationIssues);
        }
    }

    // BVA on Meridian's period (2024-01-01 to 2026-12-31, both days inclusive, UTC calendar dates).
    [Theory]
    [InlineData("2023-12-31T23:59:59Z", true)]
    [InlineData("2024-01-01T00:00:00Z", false)]
    [InlineData("2026-12-31T23:59:59Z", false)]
    [InlineData("2027-01-01T00:00:00Z", true)]
    public void RecordIntakeIssues_LossDateAtPolicyBoundary_RecordsWarningOnlyOutside(string lossDate, bool expectWarning)
    {
        var policy = TestData.MeridianPolicy();
        var claim = Claim.Create(
            TestData.ClaimNumber142,
            policy,
            ClaimSeverity.Standard,
            TestData.Now,
            DateTimeOffset.Parse(lossDate, CultureInfo.InvariantCulture),
            TestData.ValidLossDescription,
            null,
            TestData.FireCode,
            null,
            null);
        claim.AddParty(PartyRole.Claimant, PartyType.Person, "Jane", "Doe", null, ContactInfo.None, null, TestData.Now);
        AddRiskObject(claim);

        claim.RecordIntakeIssues(policy, TestData.Now);

        Assert.Equal(expectWarning, claim.ValidationIssues.Any(i => i.Code == ValidationIssueCodes.LossDateOutsidePolicyPeriod));
    }

    // Spec 5.4: no risk objects is a Warning.
    [Fact]
    public void RecordIntakeIssues_NoRiskObjects_RecordsNoRiskObjectsWarning()
    {
        var policy = TestData.MeridianPolicy();
        var claim = TestData.NewClaim(policy);
        claim.AddParty(PartyRole.Claimant, PartyType.Person, "Jane", "Doe", null, ContactInfo.None, null, TestData.Now);

        claim.RecordIntakeIssues(policy, TestData.Now);

        var issue = Assert.Single(claim.ValidationIssues);
        Assert.Equal(ValidationIssueCodes.NoRiskObjects, issue.Code);
        Assert.Equal(ValidationSeverity.Warning, issue.Severity);
    }

    // Everything missing at once: every finding is recorded, each with its own event (spec 14.1 VALIDATION_ISSUE_ADDED).
    [Fact]
    public void RecordIntakeIssues_EverythingMissing_RecordsAllIssuesAndEvents()
    {
        var claim = TestData.NewClaim(policy: null);
        claim.ClearDomainEvents();

        claim.RecordIntakeIssues(policy: null, TestData.Now);

        Assert.Equal(
            [ValidationIssueCodes.NoClaimant, ValidationIssueCodes.NoPolicyLinked, ValidationIssueCodes.NoRiskObjects],
            claim.ValidationIssues.Select(i => i.Code).ToArray());
        Assert.Equal(3, claim.DomainEvents.OfType<ValidationIssueRaised>().Count());
    }

    [Fact]
    public void RecordIntakeIssues_CalledTwice_DoesNotDuplicateOpenIssues()
    {
        var claim = TestData.NewClaim(policy: null);

        claim.RecordIntakeIssues(policy: null, TestData.Now);
        claim.RecordIntakeIssues(policy: null, TestData.Now);

        Assert.Equal(3, claim.ValidationIssues.Count);
    }

    // The policy passed in must be the claim's own, or the checks would describe another policy.
    [Fact]
    public void RecordIntakeIssues_DifferentPolicy_Throws()
    {
        var claim = CompleteClaim(TestData.MeridianPolicy());

        Assert.Throws<ArgumentException>(() => claim.RecordIntakeIssues(TestData.ArchivedPolicy(), TestData.Now));
        Assert.Throws<ArgumentException>(() => claim.RecordIntakeIssues(policy: null, TestData.Now));
    }

    #endregion

    private static Claim CompleteClaim(Policy? policy)
    {
        var claim = TestData.NewClaim(policy);
        claim.AddParty(PartyRole.Claimant, PartyType.Person, "Jane", "Doe", null, ContactInfo.None, null, TestData.Now);
        AddRiskObject(claim);
        return claim;
    }

    private static void AddRiskObject(Claim claim) =>
        claim.AddRiskObject(AssetType.Property, "Two-storey house", "Kitchen destroyed", null, isPrimary: true);
}
