using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Claims.Events;
using ClaimsModule.Domain.Common.Enums;

namespace ClaimsModule.Domain.Tests.Claims;

/// <summary>
/// The claim status workflow: the state machine (spec 4.2, BR-ST-01), the conditions for Open (BR-ST-02, BR-C-02),
/// PendingPayment and Closed (spec 4.3, CC-01 to CC-04), withdrawal, reopen (BR-ST-04) and the edit lock on Closed
/// and Withdrawn claims (decisions.md B14).
/// </summary>
public class ClaimStatusWorkflowTests
{
    private const string Reason = "Claimant confirmed in writing.";

    private static readonly ClaimReserveSummary PendingReserve = new(HasPendingTransactions: true, HasApprovedTransaction: false, HasOpenBalance: false);
    private static readonly ClaimReserveSummary ApprovedReserve = new(HasPendingTransactions: false, HasApprovedTransaction: true, HasOpenBalance: false);
    private static readonly ClaimReserveSummary OpenBalance = new(HasPendingTransactions: false, HasApprovedTransaction: true, HasOpenBalance: true);

    /// <summary>Every allowed move from a status a claim can rest in. Reopened is never a resting status.</summary>
    public static TheoryData<ClaimStatus, ClaimStatus> AllowedMoves()
    {
        var data = new TheoryData<ClaimStatus, ClaimStatus>();
        foreach (var (from, to, _) in ClaimStatusTransitionRules.All.Where(t => t.From != ClaimStatus.Reopened))
        {
            data.Add(from, to);
        }

        return data;
    }

    /// <summary>Every refused move from a status a claim can rest in, including same-status moves.</summary>
    public static TheoryData<ClaimStatus, ClaimStatus> RefusedMoves()
    {
        var data = new TheoryData<ClaimStatus, ClaimStatus>();
        foreach (var from in Enum.GetValues<ClaimStatus>().Where(s => s != ClaimStatus.Reopened))
        {
            foreach (var to in Enum.GetValues<ClaimStatus>().Where(to => !ClaimStatusTransitionRules.IsAllowed(from, to)))
            {
                data.Add(from, to);
            }
        }

        return data;
    }

    #region ChangeStatus tests

    // Spec 4.2: every listed move works when its conditions hold. Asking for Reopened ends in Open (BR-ST-04).
    [Theory]
    [MemberData(nameof(AllowedMoves))]
    public void ChangeStatus_AllowedMoveWithConditionsMet_Succeeds(ClaimStatus from, ClaimStatus to)
    {
        var claim = ClaimIn(from);

        var result = claim.ChangeStatus(to, Reason, confirmOpenReserves: true, ApprovedReserve, TestData.HandlerId, TestData.Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(to == ClaimStatus.Reopened ? ClaimStatus.Open : to, claim.Status);
    }

    // BR-ST-01: any move not in the table is refused with 422 on TargetStatus, and nothing changes.
    [Theory]
    [MemberData(nameof(RefusedMoves))]
    public void ChangeStatus_RefusedMove_FailsAndChangesNothing(ClaimStatus from, ClaimStatus to)
    {
        var claim = ClaimIn(from);
        claim.ClearDomainEvents();

        var result = claim.ChangeStatus(to, Reason, confirmOpenReserves: true, ApprovedReserve, TestData.HandlerId, TestData.Now);

        var error = Assert.Single(result.Errors);
        Assert.Equal("Claim.Status.TransitionNotAllowed", error.Code);
        Assert.Equal(ErrorType.BusinessRule, error.Type);
        Assert.Equal("TargetStatus", error.Field);
        Assert.Equal(from, claim.Status);
        Assert.Empty(claim.DomainEvents);
    }

    // BR-ST-01: the message follows spec 8 ("Transition from {from} to {to} is not permitted.") and lists the valid next statuses.
    [Fact]
    public void ChangeStatus_RefusedMove_MessageListsValidNextStatuses()
    {
        var claim = ClaimIn(ClaimStatus.Open);

        var result = claim.ChangeStatus(ClaimStatus.Draft, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.Equal(
            "Transition from Open to Draft is not permitted. Valid next statuses: UnderInvestigation, PendingPayment, Closed, Withdrawn.",
            result.Error.Description);
    }

    // Withdrawn is final: nothing is a valid next status.
    [Fact]
    public void ChangeStatus_FromWithdrawn_MessageSaysNoValidNextStatus()
    {
        var claim = ClaimIn(ClaimStatus.Withdrawn);

        var result = claim.ChangeStatus(ClaimStatus.Open, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.Equal("Transition from Withdrawn to Open is not permitted. Valid next statuses: none.", result.Error.Description);
    }

    // A status change is audited (BR-A-02): the event carries the old and new status and the reason.
    [Fact]
    public void ChangeStatus_Success_RaisesStatusChangedWithOldNewAndReason()
    {
        var claim = ClaimIn(ClaimStatus.Open);
        claim.ClearDomainEvents();

        claim.ChangeStatus(ClaimStatus.Withdrawn, "  Claimant withdrew by phone.  ", false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        var changed = Assert.IsType<ClaimStatusChanged>(Assert.Single(claim.DomainEvents));
        Assert.Equal(claim.Id, changed.ClaimId);
        Assert.Equal(ClaimStatus.Open, changed.OldStatus);
        Assert.Equal(ClaimStatus.Withdrawn, changed.NewStatus);
        Assert.Equal("Claimant withdrew by phone.", changed.Reason);
        Assert.Equal(TestData.Now, changed.OccurredAt);
    }

    // Boundary values for the reason (Claims.ClosureReason is 500 characters): 500 fits, also with spaces around it.
    [Fact]
    public void ChangeStatus_ReasonAtMaxLength_IsStored()
    {
        var claim = ClaimIn(ClaimStatus.Open);
        var reason = new string('r', Claim.ClosureReasonMaxLength);

        var result = claim.ChangeStatus(ClaimStatus.Withdrawn, $"  {reason}  ", false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(reason, claim.ClosureReason);
    }

    // 501 characters is a programming error: the validator rejects it with 422 first.
    [Fact]
    public void ChangeStatus_ReasonOverMaxLength_Throws()
    {
        var claim = ClaimIn(ClaimStatus.Open);
        var reason = new string('r', Claim.ClosureReasonMaxLength + 1);

        Assert.Throws<ArgumentException>(() =>
            claim.ChangeStatus(ClaimStatus.Withdrawn, reason, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now));
    }

    [Fact]
    public void ChangeStatus_NullReserveSummary_Throws()
    {
        var claim = ClaimIn(ClaimStatus.Draft);

        Assert.Throws<ArgumentNullException>(() =>
            claim.ChangeStatus(ClaimStatus.Open, null, false, null!, TestData.HandlerId, TestData.Now));
    }

    #endregion

    #region ChangeStatus to Open tests

    // BR-ST-02 (b), BR-C-03: a Draft claim without an active Claimant can't be opened.
    [Fact]
    public void ChangeStatus_DraftToOpenWithoutClaimant_FailsWithClaimantRequired()
    {
        var claim = TestData.NewClaim();
        TestData.AddPerson(claim, PartyRole.Witness);

        var result = claim.ChangeStatus(ClaimStatus.Open, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.Equal(ClaimErrors.ClaimantRequiredToOpen, Assert.Single(result.Errors));
        Assert.Equal(ClaimStatus.Draft, claim.Status);
    }

    // BR-ST-02 (a): an open Critical issue blocks Open.
    [Fact]
    public void ChangeStatus_DraftToOpenWithOpenCriticalIssue_FailsWithOpenCriticalIssues()
    {
        var claim = DraftWithClaimant();
        RaiseCritical(claim);

        var result = claim.ChangeStatus(ClaimStatus.Open, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.Equal(ClaimErrors.OpenCriticalIssues, Assert.Single(result.Errors));
    }

    // Spec 4.2 "or all waived": a waived Critical issue no longer blocks.
    [Fact]
    public void ChangeStatus_DraftToOpenWithWaivedCriticalIssue_Succeeds()
    {
        var claim = DraftWithClaimant();
        var issue = RaiseCritical(claim);
        claim.WaiveValidationIssue(issue.Id, TestData.HandlerId, "Confirmed by phone.", TestData.Now);

        var result = claim.ChangeStatus(ClaimStatus.Open, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.True(result.IsSuccess);
    }

    // Spec 4.2: "No critical validation issues remain": a resolved issue doesn't block.
    [Fact]
    public void ChangeStatus_DraftToOpenWithResolvedCriticalIssue_Succeeds()
    {
        var claim = DraftWithClaimant();
        RaiseCritical(claim);
        claim.ResolveValidationIssue("TEST_CRITICAL", TestData.Now);

        var result = claim.ChangeStatus(ClaimStatus.Open, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.True(result.IsSuccess);
    }

    // Spec 5.4: Warnings don't block Open (here: no policy and no risk objects).
    [Fact]
    public void ChangeStatus_DraftToOpenWithOpenWarnings_Succeeds()
    {
        var claim = DraftWithClaimant();
        claim.RecordIntakeIssues(policy: null, TestData.Now);

        var result = claim.ChangeStatus(ClaimStatus.Open, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.True(result.IsSuccess);
        Assert.Contains(claim.ValidationIssues, i => i.IsOpen && i.Severity == ValidationSeverity.Warning);
    }

    // BR-C-02: the loss-date warning "must be cleared or acknowledged before transitioning to Open" (decisions.md B15).
    [Fact]
    public void ChangeStatus_DraftToOpenWithOpenLossDateWarning_FailsWithLossDateWarningOpen()
    {
        var claim = DraftWithLossDateWarning();

        var result = claim.ChangeStatus(ClaimStatus.Open, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.Equal(ClaimErrors.LossDateWarningNotAcknowledged, Assert.Single(result.Errors));
    }

    [Fact]
    public void ChangeStatus_DraftToOpenWithAcknowledgedLossDateWarning_Succeeds()
    {
        var claim = DraftWithLossDateWarning();
        var warning = claim.ValidationIssues.Single(i => i.Code == ValidationIssueCodes.LossDateOutsidePolicyPeriod);
        claim.AcknowledgeValidationIssue(warning.Id, TestData.HandlerId, TestData.Now);

        var result = claim.ChangeStatus(ClaimStatus.Open, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.True(result.IsSuccess);
    }

    // BR-ST-03 style: every failed condition is returned, not only the first.
    [Fact]
    public void ChangeStatus_DraftToOpenWithAllConditionsFailing_ReturnsEveryCondition()
    {
        var policy = TestData.ArchivedPolicy();
        var claim = TestData.NewClaim(policy);
        claim.RecordIntakeIssues(policy, TestData.Now);

        var result = claim.ChangeStatus(ClaimStatus.Open, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.Equal(
            [ClaimErrors.OpenCriticalIssues, ClaimErrors.ClaimantRequiredToOpen, ClaimErrors.LossDateWarningNotAcknowledged],
            result.Errors);
    }

    // Spec 4.1: an Open claim has a handler; with none assigned, the user who opens the claim takes it.
    [Fact]
    public void ChangeStatus_DraftToOpen_AssignsActingUserAsHandler()
    {
        var claim = DraftWithClaimant();

        claim.ChangeStatus(ClaimStatus.Open, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.Equal(TestData.HandlerId, claim.AssignedHandlerId);
    }

    // Moving back to Open later keeps the handler already assigned.
    [Fact]
    public void ChangeStatus_UnderInvestigationToOpen_KeepsAssignedHandler()
    {
        var claim = ClaimIn(ClaimStatus.UnderInvestigation);

        claim.ChangeStatus(ClaimStatus.Open, null, false, ClaimReserveSummary.None, TestData.SupervisorId, TestData.Now);

        Assert.Equal(TestData.HandlerId, claim.AssignedHandlerId);
    }

    #endregion

    #region ChangeStatus to PendingPayment tests

    // Spec 4.2: PendingPayment needs at least one approved reserve, from Open and from UnderInvestigation.
    [Theory]
    [InlineData(ClaimStatus.Open)]
    [InlineData(ClaimStatus.UnderInvestigation)]
    public void ChangeStatus_ToPendingPaymentWithoutApprovedReserve_FailsWithApprovedReserveRequired(ClaimStatus from)
    {
        var claim = ClaimIn(from);

        var result = claim.ChangeStatus(ClaimStatus.PendingPayment, null, false, PendingReserve, TestData.HandlerId, TestData.Now);

        Assert.Equal(ClaimErrors.ApprovedReserveRequired, Assert.Single(result.Errors));
        Assert.Equal(from, claim.Status);
    }

    [Theory]
    [InlineData(ClaimStatus.Open)]
    [InlineData(ClaimStatus.UnderInvestigation)]
    public void ChangeStatus_ToPendingPaymentWithApprovedReserve_Succeeds(ClaimStatus from)
    {
        var claim = ClaimIn(from);

        var result = claim.ChangeStatus(ClaimStatus.PendingPayment, null, false, ApprovedReserve, TestData.HandlerId, TestData.Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(ClaimStatus.PendingPayment, claim.Status);
    }

    #endregion

    #region ChangeStatus to Closed tests

    // CC-01: a reserve transaction pending approval blocks closing, from every status that may close.
    [Theory]
    [InlineData(ClaimStatus.Open)]
    [InlineData(ClaimStatus.UnderInvestigation)]
    [InlineData(ClaimStatus.PendingPayment)]
    public void ChangeStatus_CloseWithPendingReserve_FailsWithCc01(ClaimStatus from)
    {
        var claim = ClaimIn(from);

        var result = claim.ChangeStatus(ClaimStatus.Closed, null, false, PendingReserve, TestData.HandlerId, TestData.Now);

        Assert.Equal(ClaimErrors.PendingReservesBlockClosure, Assert.Single(result.Errors));
        Assert.Equal(from, claim.Status);
    }

    // CC-02: an unresolved Critical issue raised after opening blocks closing.
    [Fact]
    public void ChangeStatus_CloseWithOpenCriticalIssue_FailsWithCc02()
    {
        var claim = ClaimIn(ClaimStatus.Open);
        RaiseCritical(claim);

        var result = claim.ChangeStatus(ClaimStatus.Closed, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.Equal(ClaimErrors.CriticalIssuesBlockClosure, Assert.Single(result.Errors));
    }

    // CC-02 asks for no unresolved Critical issues; a waived one counts as dealt with (decisions.md D8).
    [Fact]
    public void ChangeStatus_CloseWithWaivedCriticalIssue_Succeeds()
    {
        var claim = ClaimIn(ClaimStatus.Open);
        var issue = RaiseCritical(claim);
        claim.WaiveValidationIssue(issue.Id, TestData.HandlerId, "Confirmed by phone.", TestData.Now);

        var result = claim.ChangeStatus(ClaimStatus.Closed, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.True(result.IsSuccess);
    }

    // CC-04: reserves with a balance need confirmOpenReserves AND a justification note; either alone is not enough.
    [Theory]
    [InlineData(false, null)]
    [InlineData(false, Reason)]
    [InlineData(true, null)]
    [InlineData(true, "")]
    [InlineData(true, "   ")]
    public void ChangeStatus_CloseWithOpenBalanceNotConfirmed_FailsWithCc04(bool confirm, string? reason)
    {
        var claim = ClaimIn(ClaimStatus.Open);

        var result = claim.ChangeStatus(ClaimStatus.Closed, reason, confirm, OpenBalance, TestData.HandlerId, TestData.Now);

        Assert.Equal(ClaimErrors.OpenReservesNotConfirmed, Assert.Single(result.Errors));
        Assert.Equal(ClaimStatus.Open, claim.Status);
    }

    [Fact]
    public void ChangeStatus_CloseWithOpenBalanceConfirmedWithReason_ClosesAndStoresReason()
    {
        var claim = ClaimIn(ClaimStatus.Open);

        var result = claim.ChangeStatus(ClaimStatus.Closed, Reason, true, OpenBalance, TestData.HandlerId, TestData.Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(ClaimStatus.Closed, claim.Status);
        Assert.Equal(Reason, claim.ClosureReason);
    }

    // With no reserve balance the reason is optional; ClosedAt records the closure.
    [Fact]
    public void ChangeStatus_CloseWithoutOpenBalance_ClosesWithoutReasonAndSetsClosedAt()
    {
        var claim = ClaimIn(ClaimStatus.Open);

        var result = claim.ChangeStatus(ClaimStatus.Closed, null, false, ApprovedReserve, TestData.HandlerId, TestData.Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(TestData.Now, claim.ClosedAt);
        Assert.Null(claim.ClosureReason);
    }

    // BR-ST-03: every failed closure condition is returned, not only the first.
    [Fact]
    public void ChangeStatus_CloseWithSeveralConditionsFailing_ReturnsEveryCondition()
    {
        var claim = ClaimIn(ClaimStatus.Open);
        RaiseCritical(claim);
        var reserves = new ClaimReserveSummary(HasPendingTransactions: true, HasApprovedTransaction: true, HasOpenBalance: true);

        var result = claim.ChangeStatus(ClaimStatus.Closed, null, false, reserves, TestData.HandlerId, TestData.Now);

        Assert.Equal(
            [ClaimErrors.PendingReservesBlockClosure, ClaimErrors.CriticalIssuesBlockClosure, ClaimErrors.OpenReservesNotConfirmed],
            result.Errors);
    }

    // CC-03 can't fail through the aggregate: Open needs a Claimant and the last one can't be removed. It is still checked.
    [Fact]
    public void ChangeStatus_OpenClaim_CannotLoseItsLastClaimantBeforeClosing()
    {
        var claim = ClaimIn(ClaimStatus.Open);
        var claimant = claim.Parties.Single(p => p.PartyRole == PartyRole.Claimant);

        var removed = claim.RemoveParty(claimant.Id, TestData.Now);

        Assert.Equal(ClaimErrors.LastClaimant, removed.Error);
        Assert.True(claim.ChangeStatus(ClaimStatus.Closed, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now).IsSuccess);
    }

    #endregion

    #region ChangeStatus to Withdrawn tests

    // Spec 4.2: a withdrawal reason is required, from Open and from UnderInvestigation.
    [Theory]
    [InlineData(ClaimStatus.Open, null)]
    [InlineData(ClaimStatus.Open, "")]
    [InlineData(ClaimStatus.UnderInvestigation, "   ")]
    public void ChangeStatus_WithdrawWithoutReason_FailsWithReasonRequired(ClaimStatus from, string? reason)
    {
        var claim = ClaimIn(from);

        var result = claim.ChangeStatus(ClaimStatus.Withdrawn, reason, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.Equal(ClaimErrors.StatusReasonRequired, Assert.Single(result.Errors));
        Assert.Equal(from, claim.Status);
    }

    // The withdrawal reason shares the closure reason column (decisions.md B9); ClosedAt stays for closures only.
    [Fact]
    public void ChangeStatus_WithdrawWithReason_StoresReasonAndLeavesClosedAtEmpty()
    {
        var claim = ClaimIn(ClaimStatus.Open);

        claim.ChangeStatus(ClaimStatus.Withdrawn, Reason, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);

        Assert.Equal(ClaimStatus.Withdrawn, claim.Status);
        Assert.Equal(Reason, claim.ClosureReason);
        Assert.Null(claim.ClosedAt);
    }

    #endregion

    #region ChangeStatus to Reopened tests

    // BR-ST-04: a non-empty reopen reason is required.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ChangeStatus_ReopenWithoutReason_FailsWithReasonRequired(string? reason)
    {
        var claim = ClaimIn(ClaimStatus.Closed);

        var result = claim.ChangeStatus(ClaimStatus.Reopened, reason, false, ClaimReserveSummary.None, TestData.SupervisorId, TestData.Now);

        Assert.Equal(ClaimErrors.StatusReasonRequired, Assert.Single(result.Errors));
        Assert.Equal(ClaimStatus.Closed, claim.Status);
    }

    // BR-ST-04: "The claim immediately transitions to Open after Reopened": two status changes, the reason on the first.
    [Fact]
    public void ChangeStatus_Reopen_GoesThroughReopenedToOpenAndClearsClosure()
    {
        var claim = ClaimIn(ClaimStatus.Closed);
        claim.ClearDomainEvents();

        var result = claim.ChangeStatus(ClaimStatus.Reopened, "New evidence received.", false, ClaimReserveSummary.None, TestData.SupervisorId, TestData.Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(ClaimStatus.Open, claim.Status);
        Assert.Null(claim.ClosedAt);
        Assert.Null(claim.ClosureReason);
        Assert.Collection(
            claim.DomainEvents.Cast<ClaimStatusChanged>(),
            first =>
            {
                Assert.Equal((ClaimStatus.Closed, ClaimStatus.Reopened), (first.OldStatus, first.NewStatus));
                Assert.Equal("New evidence received.", first.Reason);
            },
            second =>
            {
                Assert.Equal((ClaimStatus.Reopened, ClaimStatus.Open), (second.OldStatus, second.NewStatus));
                Assert.Null(second.Reason);
            });
    }

    // A reopened claim follows the normal workflow again and can be closed a second time.
    [Fact]
    public void ChangeStatus_ReopenedClaim_CanBeClosedAgain()
    {
        var claim = ClaimIn(ClaimStatus.Closed);
        claim.ChangeStatus(ClaimStatus.Reopened, "New evidence received.", false, ClaimReserveSummary.None, TestData.SupervisorId, TestData.Now);

        var result = claim.ChangeStatus(ClaimStatus.Closed, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now.AddDays(1));

        Assert.True(result.IsSuccess);
        Assert.Equal(TestData.Now.AddDays(1), claim.ClosedAt);
    }

    #endregion

    #region IsLocked tests

    // Decisions.md B14: only Closed and Withdrawn claims are locked.
    [Theory]
    [InlineData(ClaimStatus.Draft, false)]
    [InlineData(ClaimStatus.Open, false)]
    [InlineData(ClaimStatus.UnderInvestigation, false)]
    [InlineData(ClaimStatus.PendingPayment, false)]
    [InlineData(ClaimStatus.Closed, true)]
    [InlineData(ClaimStatus.Withdrawn, true)]
    public void IsLocked_ByStatus(ClaimStatus status, bool expected)
    {
        Assert.Equal(expected, ClaimIn(status).IsLocked);
    }

    #endregion

    #region IsLockedStatus tests

    // The status-only check (used by document uploads) agrees with IsLocked for every status.
    [Theory]
    [InlineData(ClaimStatus.Draft, false)]
    [InlineData(ClaimStatus.Open, false)]
    [InlineData(ClaimStatus.UnderInvestigation, false)]
    [InlineData(ClaimStatus.PendingPayment, false)]
    [InlineData(ClaimStatus.Reopened, false)]
    [InlineData(ClaimStatus.Closed, true)]
    [InlineData(ClaimStatus.Withdrawn, true)]
    public void IsLockedStatus_ByStatus(ClaimStatus status, bool expected)
    {
        Assert.Equal(expected, Claim.IsLockedStatus(status));
    }

    #endregion

    #region ValidNextStatuses tests

    [Fact]
    public void ValidNextStatuses_Draft_IsOpenOnly()
    {
        Assert.Equal([ClaimStatus.Open], TestData.NewClaim().ValidNextStatuses);
    }

    #endregion

    #region AddParty tests

    [Theory]
    [InlineData(ClaimStatus.Closed)]
    [InlineData(ClaimStatus.Withdrawn)]
    public void AddParty_LockedClaim_FailsWithLocked(ClaimStatus status)
    {
        var claim = ClaimIn(status);
        var partyCount = claim.Parties.Count;
        claim.ClearDomainEvents();

        var result = claim.AddParty(PartyRole.Witness, PartyType.Person, "Sam", "Lee", null, ContactInfo.None, null, TestData.Now);

        Assert.Equal(ClaimErrors.Locked, result.Error);
        Assert.Equal(partyCount, claim.Parties.Count);
        Assert.Empty(claim.DomainEvents);
    }

    // After a reopen the claim can be edited again.
    [Fact]
    public void AddParty_ReopenedClaim_Succeeds()
    {
        var claim = ClaimIn(ClaimStatus.Closed);
        claim.ChangeStatus(ClaimStatus.Reopened, "New evidence received.", false, ClaimReserveSummary.None, TestData.SupervisorId, TestData.Now);

        var result = claim.AddParty(PartyRole.Witness, PartyType.Person, "Sam", "Lee", null, ContactInfo.None, null, TestData.Now);

        Assert.True(result.IsSuccess);
    }

    #endregion

    #region RemoveParty tests

    [Theory]
    [InlineData(ClaimStatus.Closed)]
    [InlineData(ClaimStatus.Withdrawn)]
    public void RemoveParty_LockedClaim_FailsWithLocked(ClaimStatus status)
    {
        var claim = ClaimIn(status, extraWitness: true);
        var witness = claim.Parties.Single(p => p.PartyRole == PartyRole.Witness);

        var result = claim.RemoveParty(witness.Id, TestData.Now);

        Assert.Equal(ClaimErrors.Locked, result.Error);
        Assert.True(witness.IsActive);
    }

    #endregion

    #region LinkPolicy tests

    [Theory]
    [InlineData(ClaimStatus.Closed)]
    [InlineData(ClaimStatus.Withdrawn)]
    public void LinkPolicy_LockedClaim_FailsWithLocked(ClaimStatus status)
    {
        var claim = ClaimIn(status);

        var result = claim.LinkPolicy(TestData.MeridianPolicy(), TestData.Now);

        Assert.Equal(ClaimErrors.Locked, result.Error);
        Assert.False(claim.HasPolicy);
    }

    #endregion

    #region UpdateNotes tests

    [Theory]
    [InlineData(ClaimStatus.Closed)]
    [InlineData(ClaimStatus.Withdrawn)]
    public void UpdateNotes_LockedClaim_FailsWithLocked(ClaimStatus status)
    {
        var claim = ClaimIn(status);

        var result = claim.UpdateNotes("Late note", TestData.Now);

        Assert.Equal(ClaimErrors.Locked, result.Error);
        Assert.Null(claim.Notes);
    }

    #endregion

    #region AcknowledgeValidationIssue tests

    [Theory]
    [InlineData(ClaimStatus.Closed)]
    [InlineData(ClaimStatus.Withdrawn)]
    public void AcknowledgeValidationIssue_LockedClaim_FailsWithLocked(ClaimStatus status)
    {
        var claim = ClaimIn(status);
        var warning = claim.ValidationIssues.Single(i => i.Code == ValidationIssueCodes.NoPolicyLinked);

        var result = claim.AcknowledgeValidationIssue(warning.Id, TestData.HandlerId, TestData.Now);

        Assert.Equal(ClaimErrors.Locked, result.Error);
        Assert.True(warning.IsOpen);
    }

    #endregion

    #region WaiveValidationIssue tests

    [Fact]
    public void WaiveValidationIssue_ClosedClaim_FailsWithLocked()
    {
        var claim = ClaimIn(ClaimStatus.Open);
        var issue = RaiseCritical(claim);

        // A Critical issue left open blocks closing, so the lock is checked on a claim withdrawn with it.
        claim.ChangeStatus(ClaimStatus.Withdrawn, Reason, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now);
        var result = claim.WaiveValidationIssue(issue.Id, TestData.HandlerId, "Too late.", TestData.Now);

        Assert.Equal(ClaimErrors.Locked, result.Error);
        Assert.True(issue.IsOpen);
    }

    #endregion

    #region RevalidateIntakeIssues tests

    [Theory]
    [InlineData(ClaimStatus.Closed)]
    [InlineData(ClaimStatus.Withdrawn)]
    public void RevalidateIntakeIssues_LockedClaim_FailsWithLockedAndChangesNothing(ClaimStatus status)
    {
        var claim = ClaimIn(status);
        var issueCount = claim.ValidationIssues.Count;

        var result = claim.RevalidateIntakeIssues(policy: null, TestData.Now);

        Assert.Equal(ClaimErrors.Locked, result.Error);
        Assert.Equal(issueCount, claim.ValidationIssues.Count);
    }

    #endregion

    /// <summary>
    /// A claim without a policy, with a Claimant and its intake issues (open Warnings only), moved to
    /// <paramref name="status"/> by the handler through allowed moves.
    /// </summary>
    private static Claim ClaimIn(ClaimStatus status, bool extraWitness = false)
    {
        var claim = DraftWithClaimant();
        if (extraWitness)
        {
            TestData.AddPerson(claim, PartyRole.Witness, "Sam", "Lee");
        }

        claim.RecordIntakeIssues(policy: null, TestData.Now);

        var path = status switch
        {
            ClaimStatus.Draft => [],
            ClaimStatus.Open => [ClaimStatus.Open],
            ClaimStatus.UnderInvestigation => [ClaimStatus.Open, ClaimStatus.UnderInvestigation],
            ClaimStatus.PendingPayment => [ClaimStatus.Open, ClaimStatus.PendingPayment],
            ClaimStatus.Closed => [ClaimStatus.Open, ClaimStatus.Closed],
            ClaimStatus.Withdrawn => new[] { ClaimStatus.Open, ClaimStatus.Withdrawn },
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "A claim never rests in this status."),
        };

        foreach (var next in path)
        {
            var moved = claim.ChangeStatus(next, Reason, false, ApprovedReserve, TestData.HandlerId, TestData.Now);
            Assert.True(moved.IsSuccess);
        }

        return claim;
    }

    private static Claim DraftWithClaimant()
    {
        var claim = TestData.NewClaim();
        TestData.AddPerson(claim, PartyRole.Claimant);
        return claim;
    }

    /// <summary>A Draft claim on the expired policy, so its loss date falls outside the policy period (BR-C-02).</summary>
    private static Claim DraftWithLossDateWarning()
    {
        var policy = TestData.ArchivedPolicy();
        var claim = TestData.NewClaim(policy);
        TestData.AddPerson(claim, PartyRole.Claimant);
        claim.RecordIntakeIssues(policy, TestData.Now);
        return claim;
    }

    private static ClaimValidationIssue RaiseCritical(Claim claim)
    {
        claim.RaiseValidationIssue("TEST_CRITICAL", ValidationSeverity.Critical, "A Critical finding for the test.", TestData.Now);
        return claim.ValidationIssues.Single(i => i.Code == "TEST_CRITICAL" && i.IsOpen);
    }
}
