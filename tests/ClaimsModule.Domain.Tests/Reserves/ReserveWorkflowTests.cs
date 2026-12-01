using System.Globalization;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Common.Enums;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using ClaimsModule.Domain.Reserves.Events;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Domain.Tests.Reserves;

/// <summary>
/// The reserve workflow on <see cref="ReserveComponent"/>: submit, reverse, approve, reject and retract
/// (spec 6.3, 6.4, 7.2 BR-R-01 to BR-R-05; ARCHITECTURE 11.1).
/// </summary>
public class ReserveWorkflowTests
{
    private static decimal D(string value) => decimal.Parse(value, CultureInfo.InvariantCulture);

    #region Submit tests

    // Spec 6.3 / BR-R-02 boundaries: the transaction's amount decides the authority; ≤ 10k is auto-approved.
    [Theory]
    [InlineData("0.01", RequiredAuthority.None, ApprovalStatus.AutoApproved)]
    [InlineData("10000", RequiredAuthority.None, ApprovalStatus.AutoApproved)]
    [InlineData("10000.01", RequiredAuthority.Supervisor, ApprovalStatus.PendingApproval)]
    [InlineData("100000", RequiredAuthority.Supervisor, ApprovalStatus.PendingApproval)]
    [InlineData("100000.01", RequiredAuthority.Manager, ApprovalStatus.PendingApproval)]
    public void Submit_Amount_GetsSpecAuthorityAndStatus(string amount, RequiredAuthority authority, ApprovalStatus status)
    {
        var scenario = new ReserveScenario();

        var transaction = scenario.Submitted(D(amount));

        Assert.Equal(authority, transaction.RequiredAuthority);
        Assert.Equal(status, transaction.ApprovalStatus);
    }

    // Spec 6.3: an auto-approved reserve updates the balance at once and is queued for GL posting.
    [Fact]
    public void Submit_WithinAutoApprovalLimit_UpdatesBalanceAndQueuesPosting()
    {
        var scenario = new ReserveScenario().WithBalance(2_000m);

        var transaction = scenario.Submitted(10_000m);

        Assert.Equal(12_000m, scenario.Component.CurrentAmount);
        Assert.Equal(2_000m, transaction.PreviousBalance);
        Assert.Equal(12_000m, transaction.NewBalance);
        Assert.Equal(PostingStatus.Pending, transaction.PostingStatus);
        Assert.Equal(TestData.Now, transaction.ApprovedAt);
        Assert.Null(transaction.ApprovedByUserId);
    }

    // BR-A-02: RESERVE_CREATED and RESERVE_AUTO_APPROVED both come from events.
    [Fact]
    public void Submit_WithinAutoApprovalLimit_RaisesSubmittedAndAutoApproved()
    {
        var scenario = new ReserveScenario();

        var transaction = scenario.Submitted(5_000m);

        Assert.Collection(
            scenario.Component.DomainEvents,
            e =>
            {
                var submitted = Assert.IsType<ReserveTransactionSubmitted>(e);
                Assert.Equal(transaction.Id, submitted.TransactionId);
                Assert.Equal(scenario.Claim.Id, submitted.ClaimId);
                Assert.Equal(5_000m, submitted.Amount);
                Assert.Equal(RequiredAuthority.None, submitted.RequiredAuthority);
                Assert.False(submitted.ExceedsClaimLimit);
            },
            e =>
            {
                var approved = Assert.IsType<ReserveTransactionAutoApproved>(e);
                Assert.Equal(5_000m, approved.NewBalance);
            });
    }

    // Spec 6.4: above the limit the reserve waits; no balance change and nothing to post until approval.
    [Fact]
    public void Submit_AboveAutoApprovalLimit_WaitsWithoutChangingBalance()
    {
        var scenario = new ReserveScenario();

        var transaction = scenario.Submitted(25_000m);

        Assert.True(transaction.IsPending);
        Assert.Equal(0m, scenario.Component.CurrentAmount);
        Assert.Null(transaction.NewBalance);
        Assert.Equal(PostingStatus.NotApplicable, transaction.PostingStatus);
        Assert.IsType<ReserveTransactionSubmitted>(Assert.Single(scenario.Component.DomainEvents));
    }

    // Decisions T1 / B17: every submission touches the claim, so its row version moves.
    [Fact]
    public void Submit_Success_RecordsReserveChangeOnClaim()
    {
        var scenario = new ReserveScenario();

        scenario.Submitted(25_000m);

        Assert.Equal(1, scenario.Claim.ReserveVersion);
    }

    // ARCHITECTURE 11.1 #1 / BR-R-01: an Add must be above zero on Indemnity, Expense and ALAE.
    [Theory]
    [InlineData(ReserveComponentType.Indemnity, "0")]
    [InlineData(ReserveComponentType.Indemnity, "-0.01")]
    [InlineData(ReserveComponentType.Expense, "0")]
    [InlineData(ReserveComponentType.Expense, "-500")]
    [InlineData(ReserveComponentType.ALAE, "0")]
    [InlineData(ReserveComponentType.ALAE, "-500")]
    public void Submit_AddNotAboveZero_FailsWithSpecMessage(ReserveComponentType type, string amount)
    {
        var scenario = new ReserveScenario(type);

        var result = scenario.Submit(D(amount));

        Assert.Equal("Reserve.AmountMustBePositive", result.Error.Code);
        Assert.Equal("Reserve amount must be greater than zero.", result.Error.Description);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Amount", result.Error.Field);
    }

    // Boundary: the smallest positive amount is accepted.
    [Fact]
    public void Submit_AddOfOneCent_Succeeds()
    {
        Assert.True(new ReserveScenario().Submit(0.01m).IsSuccess);
    }

    // BR-R-01: SubrogationRecoverable may be negative (spec 6.2 example: −$8,000).
    [Fact]
    public void Submit_NegativeAddOnSubrogation_IsAutoApproved()
    {
        var scenario = new ReserveScenario(ReserveComponentType.SubrogationRecoverable);

        var transaction = scenario.Submitted(-8_000m);

        Assert.Equal(ApprovalStatus.AutoApproved, transaction.ApprovalStatus);
        Assert.Equal(-8_000m, scenario.Component.CurrentAmount);
    }

    // A zero change means nothing, on any component and for any type.
    [Theory]
    [InlineData(ReserveComponentType.SubrogationRecoverable, ReserveTransactionType.Add)]
    [InlineData(ReserveComponentType.SubrogationRecoverable, ReserveTransactionType.Adjust)]
    [InlineData(ReserveComponentType.Indemnity, ReserveTransactionType.Adjust)]
    public void Submit_ZeroAmount_Fails(ReserveComponentType componentType, ReserveTransactionType type)
    {
        var result = new ReserveScenario(componentType).Submit(0m, type);

        Assert.Equal("Reserve.AmountMustNotBeZero", result.Error.Code);
    }

    // ARCHITECTURE 11.1 #2: Adjust −5,000 on 20,000 is accepted; the new balance is 15,000.
    [Fact]
    public void Submit_AdjustDownWithinBalance_NewBalanceIsLower()
    {
        var scenario = new ReserveScenario().WithBalance(20_000m);

        var transaction = scenario.Submitted(-5_000m, ReserveTransactionType.Adjust);

        Assert.Equal(15_000m, transaction.NewBalance);
        Assert.Equal(15_000m, scenario.Component.CurrentAmount);
    }

    // ARCHITECTURE 11.1 #3: Adjust −25,000 on 20,000 is refused, the balance would go below zero.
    [Fact]
    public void Submit_AdjustBelowZero_Fails()
    {
        var scenario = new ReserveScenario().WithBalance(20_000m);

        var result = scenario.Submit(-25_000m, ReserveTransactionType.Adjust);

        Assert.Equal("Reserve.BalanceWouldBeNegative", result.Error.Code);
        Assert.Equal(ErrorType.BusinessRule, result.Error.Type);
    }

    // Boundary of 11.1 #3: down to exactly zero is allowed, one cent more is not.
    [Theory]
    [InlineData("-20000", true)]
    [InlineData("-20000.01", false)]
    public void Submit_AdjustToZeroBoundary_OnlyBelowZeroFails(string amount, bool expectedSuccess)
    {
        var scenario = new ReserveScenario().WithBalance(20_000m);

        Assert.Equal(expectedSuccess, scenario.Submit(D(amount), ReserveTransactionType.Adjust).IsSuccess);
    }

    // ARCHITECTURE 11.1 #4: SubrogationRecoverable may be adjusted below zero.
    [Fact]
    public void Submit_AdjustSubrogationBelowZero_Succeeds()
    {
        var scenario = new ReserveScenario(ReserveComponentType.SubrogationRecoverable).WithBalance(2_000m);

        var transaction = scenario.Submitted(-6_000m, ReserveTransactionType.Adjust);

        Assert.Equal(-4_000m, transaction.NewBalance);
    }

    // ARCHITECTURE 11.1 #5: Adjust −8,000 (absolute ≤ 10k) is auto-approved and queued for posting.
    [Fact]
    public void Submit_SmallDecrease_IsAutoApprovedAndQueued()
    {
        var scenario = new ReserveScenario().WithBalance(20_000m);

        var transaction = scenario.Submitted(-8_000m, ReserveTransactionType.Adjust);

        Assert.Equal(ApprovalStatus.AutoApproved, transaction.ApprovalStatus);
        Assert.Equal(PostingStatus.Pending, transaction.PostingStatus);
    }

    // ARCHITECTURE 11.1 #6: Adjust −50,000 needs a supervisor.
    [Fact]
    public void Submit_MediumDecrease_NeedsSupervisor()
    {
        var scenario = new ReserveScenario().WithBalance(60_000m);

        var transaction = scenario.Submitted(-50_000m, ReserveTransactionType.Adjust);

        Assert.True(transaction.IsPending);
        Assert.Equal(RequiredAuthority.Supervisor, transaction.RequiredAuthority);
    }

    // ARCHITECTURE 11.1 #7: Adjust −150,000 needs a manager.
    [Fact]
    public void Submit_LargeDecrease_NeedsManager()
    {
        var scenario = new ReserveScenario().WithBalance(200_000m);

        var transaction = scenario.Submitted(-150_000m, ReserveTransactionType.Adjust);

        Assert.True(transaction.IsPending);
        Assert.Equal(RequiredAuthority.Manager, transaction.RequiredAuthority);
    }

    // ARCHITECTURE 4.5 / decision B14: no reserve changes on a Closed or Withdrawn claim.
    [Theory]
    [InlineData(ClaimStatus.Closed)]
    [InlineData(ClaimStatus.Withdrawn)]
    public void Submit_LockedClaim_FailsAndAddsNothing(ClaimStatus lockedStatus)
    {
        var scenario = new ReserveScenario().WithLockedClaim(lockedStatus);
        var versionBefore = scenario.Claim.ReserveVersion;

        var result = scenario.Submit(5_000m);

        Assert.Equal("Claim.Locked", result.Error.Code);
        Assert.Empty(scenario.Component.Transactions);
        Assert.Equal(versionBefore, scenario.Claim.ReserveVersion);
    }

    // BR-C-06: reserves are blocked until a policy is linked, with the spec's text.
    [Fact]
    public void Submit_ClaimWithoutPolicy_FailsWithSpecMessage()
    {
        var scenario = new ReserveScenario(withPolicy: false);

        var result = scenario.Submit(5_000m);

        Assert.Equal("Reserve.PolicyRequired", result.Error.Code);
        Assert.Equal(
            "No policy linked — claim requires policy association before financial actions are permitted.", result.Error.Description);
        Assert.Empty(scenario.Component.Transactions);
        Assert.Equal(1, scenario.Component.NextChangeSequence);
        Assert.Empty(scenario.Component.DomainEvents);
    }

    // Spec 9.6: ChangeReason is required, NVARCHAR(500).
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Submit_BlankReason_Fails(string? reason)
    {
        var result = new ReserveScenario().Submit(5_000m, reason: reason);

        Assert.Equal("Reserve.ChangeReasonRequired", result.Error.Code);
        Assert.Equal("ChangeReason", result.Error.Field);
    }

    // Boundary of NVARCHAR(500).
    [Theory]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void Submit_ReasonLength_AtMost500(int length, bool expectedSuccess)
    {
        var result = new ReserveScenario().Submit(5_000m, reason: new string('r', length));

        Assert.Equal(expectedSuccess, result.IsSuccess);
    }

    // Decision D3: a component holds one currency.
    [Fact]
    public void Submit_OtherCurrency_Fails()
    {
        var scenario = new ReserveScenario();

        var result = scenario.Component.Submit(
            scenario.Claim, ReserveTransactionType.Add, new Money(5_000m, "EUR"), ReserveScenario.Reason, TestData.HandlerId, 0m,
            ReserveScenario.Policy, TestData.Now);

        Assert.Equal("Reserve.CurrencyMismatch", result.Error.Code);
    }

    [Fact]
    public void Submit_AnotherClaim_Throws()
    {
        var scenario = new ReserveScenario();
        var otherClaim = TestData.NewClaim(TestData.MeridianPolicy());

        Assert.Throws<ArgumentException>(() => scenario.Component.Submit(
            otherClaim, ReserveTransactionType.Add, Money.Usd(5_000m), ReserveScenario.Reason, TestData.HandlerId, 0m,
            ReserveScenario.Policy, TestData.Now));
    }

    // A reversal has its own method, which works out the amount.
    [Fact]
    public void Submit_ReverseType_Throws()
    {
        Assert.Throws<ArgumentException>(() => new ReserveScenario().Submit(5_000m, ReserveTransactionType.Reverse));
    }

    [Fact]
    public void Submit_NegativeClaimTotal_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReserveScenario().Submit(5_000m, approvedClaimTotal: -1m));
    }

    // BR-R-05 boundary: reaching exactly $10M is fine, so a small reserve is still auto-approved.
    [Fact]
    public void Submit_TotalReachesExactlyTenMillion_IsAutoApprovedWithoutWarning()
    {
        var submission = new ReserveScenario().Submit(5_000m, approvedClaimTotal: 9_995_000m).Value;

        Assert.False(submission.ExceedsClaimLimit);
        Assert.Equal(ApprovalStatus.AutoApproved, submission.Transaction.ApprovalStatus);
    }

    // BR-R-05 / decision B18: one cent over $10M gives the warning and needs a Manager, even for a small amount.
    [Fact]
    public void Submit_TotalAboveTenMillion_WarnsAndNeedsManager()
    {
        var scenario = new ReserveScenario();

        var submission = scenario.Submit(5_000.01m, approvedClaimTotal: 9_995_000m).Value;

        Assert.True(submission.ExceedsClaimLimit);
        Assert.True(submission.Transaction.IsPending);
        Assert.Equal(RequiredAuthority.Manager, submission.Transaction.RequiredAuthority);
        Assert.Equal(0m, scenario.Component.CurrentAmount);
        Assert.True(Assert.IsType<ReserveTransactionSubmitted>(Assert.Single(scenario.Component.DomainEvents)).ExceedsClaimLimit);
        Assert.Equal("Total reserves will exceed $10,000,000. Manager override required.", ReserveSubmission.ClaimLimitWarning);
    }

    // BR-R-05: with the Manager's override flag set, the normal tiers apply.
    [Fact]
    public void Submit_TotalAboveTenMillionWithOverride_UsesNormalTiers()
    {
        var scenario = new ReserveScenario();
        scenario.Claim.SetReserveLimitOverride(TestData.ManagerId, UserRole.Manager, TestData.Now);

        var submission = scenario.Submit(5_000m, approvedClaimTotal: 10_500_000m).Value;

        Assert.False(submission.ExceedsClaimLimit);
        Assert.Equal(ApprovalStatus.AutoApproved, submission.Transaction.ApprovalStatus);
    }

    // Decision B6: SubrogationRecoverable doesn't count towards the $10M total.
    [Fact]
    public void Submit_SubrogationAboveTenMillionTotal_NoWarning()
    {
        var submission = new ReserveScenario(ReserveComponentType.SubrogationRecoverable).Submit(5_000m, approvedClaimTotal: 9_999_999m).Value;

        Assert.False(submission.ExceedsClaimLimit);
    }

    // A decrease never needs the override, even when the claim is already above $10M.
    [Fact]
    public void Submit_DecreaseWhileAboveTenMillion_NoWarning()
    {
        var scenario = new ReserveScenario().WithBalance(20_000m);

        var submission = scenario.Submit(-5_000m, ReserveTransactionType.Adjust, approvedClaimTotal: 10_500_000m).Value;

        Assert.False(submission.ExceedsClaimLimit);
        Assert.Equal(ApprovalStatus.AutoApproved, submission.Transaction.ApprovalStatus);
    }

    #endregion

    #region SubmitReversal tests

    // Reverse takes the balance back to zero; its amount is minus the balance.
    [Fact]
    public void SubmitReversal_LargeBalance_PendingWithMinusBalance()
    {
        var scenario = new ReserveScenario().WithBalance(20_000m);

        var transaction = scenario.SubmitReversal().Value.Transaction;

        Assert.Equal(ReserveTransactionType.Reverse, transaction.TransactionType);
        Assert.Equal(-20_000m, transaction.Amount);
        Assert.Equal(RequiredAuthority.Supervisor, transaction.RequiredAuthority);
        Assert.True(transaction.IsPending);
    }

    [Fact]
    public void SubmitReversal_SmallBalance_AutoApprovedToZero()
    {
        var scenario = new ReserveScenario().WithBalance(8_000m);

        var transaction = scenario.SubmitReversal().Value.Transaction;

        Assert.Equal(ApprovalStatus.AutoApproved, transaction.ApprovalStatus);
        Assert.Equal(0m, scenario.Component.CurrentAmount);
    }

    // A negative subrogation balance is reversed with a positive amount.
    [Fact]
    public void SubmitReversal_NegativeSubrogation_ReversesToZero()
    {
        var scenario = new ReserveScenario(ReserveComponentType.SubrogationRecoverable).WithBalance(-8_000m);

        var transaction = scenario.SubmitReversal().Value.Transaction;

        Assert.Equal(8_000m, transaction.Amount);
        Assert.Equal(0m, scenario.Component.CurrentAmount);
    }

    [Fact]
    public void SubmitReversal_ZeroBalance_Fails()
    {
        var result = new ReserveScenario().SubmitReversal();

        Assert.Equal("Reserve.NothingToReverse", result.Error.Code);
    }

    [Fact]
    public void SubmitReversal_LockedClaim_Fails()
    {
        var scenario = new ReserveScenario().WithBalance(5_000m).WithLockedClaim(ClaimStatus.Withdrawn);

        Assert.Equal("Claim.Locked", scenario.SubmitReversal().Error.Code);
    }

    #endregion

    #region Approve tests

    // Spec 6.4: on approve the reserve is Approved, the balance moves and it is queued for GL posting.
    [Fact]
    public void Approve_Pending_ApprovesAndQueuesPosting()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);
        scenario.Component.ClearDomainEvents();

        var result = scenario.Approve(pending.Id, TestData.SupervisorId, UserRole.Supervisor);

        Assert.True(result.IsSuccess);
        Assert.Equal(ApprovalStatus.Approved, pending.ApprovalStatus);
        Assert.Equal(TestData.SupervisorId, pending.ApprovedByUserId);
        Assert.Equal(TestData.Now, pending.ApprovedAt);
        Assert.Equal(PostingStatus.Pending, pending.PostingStatus);
        Assert.Equal(50_000m, scenario.Component.CurrentAmount);
        var approved = Assert.IsType<ReserveTransactionApproved>(Assert.Single(scenario.Component.DomainEvents));
        Assert.Equal(TestData.SupervisorId, approved.ApprovedByUserId);
        Assert.Equal(50_000m, approved.NewBalance);
    }

    // ARCHITECTURE 4.5: the balances are those at approval time, not at submission.
    [Fact]
    public void Approve_AfterAnotherApproval_UsesBalanceAtApprovalTime()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);
        scenario.Submitted(5_000m);

        scenario.Approve(pending.Id);

        Assert.Equal(5_000m, pending.PreviousBalance);
        Assert.Equal(55_000m, pending.NewBalance);
    }

    // Decisions T1 / B17.
    [Fact]
    public void Approve_Success_RecordsReserveChangeOnClaim()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);

        scenario.Approve(pending.Id);

        Assert.Equal(2, scenario.Claim.ReserveVersion);
    }

    // BR-R-03: no self-approval, even when the role covers the amount; the spec's message.
    [Theory]
    [InlineData(UserRole.Supervisor)]
    [InlineData(UserRole.Manager)]
    public void Approve_OwnSubmission_FailsWithSpecMessage(UserRole role)
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m, userId: TestData.SupervisorId);

        var result = scenario.Approve(pending.Id, TestData.SupervisorId, role);

        Assert.Equal("Reserve.SelfApproval", result.Error.Code);
        Assert.Equal("Self-approval is not permitted.", result.Error.Description);
        Assert.Equal(ErrorType.BusinessRule, result.Error.Type);
        Assert.True(pending.IsPending);
    }

    // BR-R-02 / spec 3: who may approve each tier. ARCHITECTURE 11.1 #7: a supervisor can't approve above 100k.
    [Theory]
    [InlineData("50000", UserRole.Handler, false)]
    [InlineData("50000", UserRole.Supervisor, true)]
    [InlineData("50000", UserRole.Manager, true)]
    [InlineData("150000", UserRole.Handler, false)]
    [InlineData("150000", UserRole.Supervisor, false)]
    [InlineData("150000", UserRole.Manager, true)]
    public void Approve_Role_MustCoverRequiredAuthority(string amount, UserRole role, bool expectedSuccess)
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(D(amount));

        var result = scenario.Approve(pending.Id, TestData.SupervisorId, role);

        Assert.Equal(expectedSuccess, result.IsSuccess);
        if (!expectedSuccess)
        {
            Assert.Equal("Reserve.InsufficientAuthority", result.Error.Code);
            Assert.Equal("Your role does not have authority to approve this reserve amount.", result.Error.Description);
        }
    }

    // ARCHITECTURE 11.1 #7 with a decrease: −150,000 approved by a supervisor fails.
    [Fact]
    public void Approve_LargeDecreaseBySupervisor_Fails()
    {
        var scenario = new ReserveScenario().WithBalance(200_000m);
        var pending = scenario.Submitted(-150_000m, ReserveTransactionType.Adjust);

        var result = scenario.Approve(pending.Id, TestData.SupervisorId, UserRole.Supervisor);

        Assert.Equal("Reserve.InsufficientAuthority", result.Error.Code);
    }

    // ARCHITECTURE 11.1 #8: two pending decreases that together go below zero; the second approval fails.
    [Fact]
    public void Approve_SecondDecreaseBelowZero_FailsBecauseBalanceIsRechecked()
    {
        var scenario = new ReserveScenario().WithBalance(20_000m);
        var first = scenario.Submitted(-15_000m, ReserveTransactionType.Adjust);
        var second = scenario.Submitted(-15_000m, ReserveTransactionType.Adjust);

        Assert.True(scenario.Approve(first.Id).IsSuccess);
        var result = scenario.Approve(second.Id);

        Assert.Equal("Reserve.BalanceWouldBeNegative", result.Error.Code);
        Assert.Equal(5_000m, scenario.Component.CurrentAmount);
        Assert.True(second.IsPending);
    }

    // BR-R-05: the cap is checked again at approval time; without the override the approval fails.
    [Fact]
    public void Approve_TotalNowAboveTenMillion_FailsWithoutOverride()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);

        var result = scenario.Approve(pending.Id, approvedClaimTotal: 9_960_000m);

        Assert.Equal("Reserve.ClaimLimitOverrideRequired", result.Error.Code);
        Assert.True(pending.IsPending);
    }

    // BR-R-05: once a Manager sets the override, the same approval succeeds.
    [Fact]
    public void Approve_TotalAboveTenMillionWithOverride_Succeeds()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);
        scenario.Claim.SetReserveLimitOverride(TestData.ManagerId, UserRole.Manager, TestData.Now);

        var result = scenario.Approve(pending.Id, approvedClaimTotal: 9_960_000m);

        Assert.True(result.IsSuccess);
    }

    // BR-R-05 boundary at approval: exactly $10M is allowed.
    [Theory]
    [InlineData("9950000", true)]
    [InlineData("9950000.01", false)]
    public void Approve_TotalBoundary_ExactlyTenMillionAllowed(string total, bool expectedSuccess)
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);

        Assert.Equal(expectedSuccess, scenario.Approve(pending.Id, approvedClaimTotal: D(total)).IsSuccess);
    }

    // Decision B20: a reversal is refused if the balance moved after it was submitted.
    [Fact]
    public void Approve_ReversalAfterBalanceChanged_Fails()
    {
        var scenario = new ReserveScenario().WithBalance(20_000m);
        var reversal = scenario.SubmitReversal().Value.Transaction;
        scenario.Submitted(5_000m);

        var result = scenario.Approve(reversal.Id);

        Assert.Equal("Reserve.BalanceChangedSinceReversal", result.Error.Code);
    }

    [Fact]
    public void Approve_ReversalWithUnchangedBalance_TakesBalanceToZero()
    {
        var scenario = new ReserveScenario().WithBalance(20_000m);
        var reversal = scenario.SubmitReversal().Value.Transaction;

        Assert.True(scenario.Approve(reversal.Id).IsSuccess);
        Assert.Equal(0m, scenario.Component.CurrentAmount);
    }

    // Spec 6.4: only a pending transaction can be approved.
    [Fact]
    public void Approve_AutoApproved_FailsNotPending()
    {
        var scenario = new ReserveScenario();
        var autoApproved = scenario.Submitted(5_000m);

        Assert.Equal("Reserve.Transaction.NotPending", scenario.Approve(autoApproved.Id).Error.Code);
    }

    [Fact]
    public void Approve_AlreadyApproved_FailsNotPending()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);
        scenario.Approve(pending.Id);

        Assert.Equal("Reserve.Transaction.NotPending", scenario.Approve(pending.Id).Error.Code);
        Assert.Equal(50_000m, scenario.Component.CurrentAmount);
    }

    [Fact]
    public void Approve_Rejected_FailsNotPending()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);
        scenario.Reject(pending.Id);

        Assert.Equal("Reserve.Transaction.NotPending", scenario.Approve(pending.Id).Error.Code);
    }

    [Fact]
    public void Approve_Retracted_FailsNotPending()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);
        scenario.Retract(pending.Id);

        Assert.Equal("Reserve.Transaction.NotPending", scenario.Approve(pending.Id).Error.Code);
    }

    [Fact]
    public void Approve_UnknownTransaction_FailsNotFound()
    {
        var result = new ReserveScenario().Approve(Guid.NewGuid());

        Assert.Equal("Reserve.Transaction.NotFound", result.Error.Code);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    // ARCHITECTURE 4.5 / B14: a pending reserve can't be approved once the claim is locked.
    [Fact]
    public void Approve_LockedClaim_Fails()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);
        scenario.WithLockedClaim(ClaimStatus.Withdrawn);

        Assert.Equal("Claim.Locked", scenario.Approve(pending.Id).Error.Code);
    }

    // A failed approval changes nothing.
    [Fact]
    public void Approve_Failure_ChangesNothing()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);
        scenario.Component.ClearDomainEvents();

        scenario.Approve(pending.Id, TestData.SupervisorId, UserRole.Handler);

        Assert.Equal(1, scenario.Claim.ReserveVersion);
        Assert.Empty(scenario.Component.DomainEvents);
        Assert.Null(pending.ApprovedByUserId);
    }

    #endregion

    #region Reject tests

    // Spec 6.4 / BR-R-04: rejected with a reason; it stays in history and the balance doesn't move.
    [Fact]
    public void Reject_Pending_RecordsReasonAndKeepsBalance()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);
        scenario.Component.ClearDomainEvents();

        var result = scenario.Reject(pending.Id, TestData.SupervisorId, UserRole.Supervisor, "  Estimate too high  ");

        Assert.True(result.IsSuccess);
        Assert.Equal(ApprovalStatus.Rejected, pending.ApprovalStatus);
        Assert.Equal(TestData.SupervisorId, pending.RejectedByUserId);
        Assert.Equal(TestData.Now, pending.RejectedAt);
        Assert.Equal("Estimate too high", pending.RejectionReason);
        Assert.Equal(PostingStatus.NotApplicable, pending.PostingStatus);
        Assert.Equal(0m, scenario.Component.CurrentAmount);
        Assert.Equal(2, scenario.Claim.ReserveVersion);
        var rejected = Assert.IsType<ReserveTransactionRejected>(Assert.Single(scenario.Component.DomainEvents));
        Assert.Equal("Estimate too high", rejected.Reason);
    }

    // BR-R-04: after a rejection the submitter submits a new transaction; the rejected one stays in history.
    [Fact]
    public void Reject_ThenResubmit_KeepsRejectedAndAddsNew()
    {
        var scenario = new ReserveScenario();
        var rejected = scenario.Submitted(50_000m);
        scenario.Reject(rejected.Id);

        var revised = scenario.Submitted(40_000m);

        Assert.Equal(2, scenario.Component.Transactions.Count);
        Assert.Equal(ApprovalStatus.Rejected, rejected.ApprovalStatus);
        Assert.Equal(2, revised.ChangeSequence);
    }

    // Decision B19: the submitter retracts instead of rejecting.
    [Fact]
    public void Reject_OwnSubmission_Fails()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m, userId: TestData.SupervisorId);

        var result = scenario.Reject(pending.Id, TestData.SupervisorId, UserRole.Supervisor);

        Assert.Equal("Reserve.SelfRejection", result.Error.Code);
    }

    // Spec 3: supervisors approve or reject up to $100k; managers above.
    [Theory]
    [InlineData("50000", UserRole.Handler, false)]
    [InlineData("50000", UserRole.Supervisor, true)]
    [InlineData("150000", UserRole.Supervisor, false)]
    [InlineData("150000", UserRole.Manager, true)]
    public void Reject_Role_MustCoverRequiredAuthority(string amount, UserRole role, bool expectedSuccess)
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(D(amount));

        Assert.Equal(expectedSuccess, scenario.Reject(pending.Id, TestData.SupervisorId, role).IsSuccess);
    }

    // Spec 6.4: the rejection reason is recorded, so it is required (at most 500 characters).
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Reject_BlankReason_Fails(string? reason)
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);

        var result = scenario.Reject(pending.Id, reason: reason);

        Assert.Equal("Reserve.RejectionReasonRequired", result.Error.Code);
        Assert.True(pending.IsPending);
    }

    [Theory]
    [InlineData(500, true)]
    [InlineData(501, false)]
    public void Reject_ReasonLength_AtMost500(int length, bool expectedSuccess)
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);

        Assert.Equal(expectedSuccess, scenario.Reject(pending.Id, reason: new string('r', length)).IsSuccess);
    }

    [Fact]
    public void Reject_AutoApproved_FailsNotPending()
    {
        var scenario = new ReserveScenario();
        var autoApproved = scenario.Submitted(5_000m);

        Assert.Equal("Reserve.Transaction.NotPending", scenario.Reject(autoApproved.Id).Error.Code);
    }

    // Decision B21: a pending reserve on a locked claim can still be rejected, so it doesn't hang forever.
    [Fact]
    public void Reject_LockedClaim_Succeeds()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);
        scenario.WithLockedClaim(ClaimStatus.Withdrawn);

        Assert.True(scenario.Reject(pending.Id).IsSuccess);
    }

    #endregion

    #region Retract tests

    // Spec 6.4: the submitter retracts a pending reserve; it becomes Cancelled and the balance doesn't move.
    [Fact]
    public void Retract_BySubmitter_Cancels()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);
        scenario.Component.ClearDomainEvents();

        var result = scenario.Retract(pending.Id, TestData.HandlerId);

        Assert.True(result.IsSuccess);
        Assert.Equal(ApprovalStatus.Cancelled, pending.ApprovalStatus);
        Assert.Equal(TestData.Now, pending.CancelledAt);
        Assert.Equal(PostingStatus.NotApplicable, pending.PostingStatus);
        Assert.Equal(0m, scenario.Component.CurrentAmount);
        Assert.Equal(2, scenario.Claim.ReserveVersion);
        Assert.IsType<ReserveTransactionRetracted>(Assert.Single(scenario.Component.DomainEvents));
    }

    // Spec 6.4 / 12: only the submitter may retract.
    [Fact]
    public void Retract_BySomeoneElse_IsForbidden()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m, userId: TestData.HandlerId);

        var result = scenario.Retract(pending.Id, TestData.ManagerId);

        Assert.Equal("Reserve.OnlySubmitterCanRetract", result.Error.Code);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
        Assert.True(pending.IsPending);
    }

    // Spec 6.4: to change a pending amount, retract it and submit a new one.
    [Fact]
    public void Retract_ThenSubmitRevisedAmount_AddsNewTransaction()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);
        scenario.Retract(pending.Id);

        var revised = scenario.Submitted(45_000m);

        Assert.Equal(2, revised.ChangeSequence);
        Assert.Equal(50_000m, pending.Amount);
        Assert.Equal(ApprovalStatus.Cancelled, pending.ApprovalStatus);
    }

    [Fact]
    public void Retract_AutoApproved_FailsNotPending()
    {
        var scenario = new ReserveScenario();
        var autoApproved = scenario.Submitted(5_000m);

        Assert.Equal("Reserve.Transaction.NotPending", scenario.Retract(autoApproved.Id).Error.Code);
    }

    // Decision B21.
    [Fact]
    public void Retract_LockedClaim_Succeeds()
    {
        var scenario = new ReserveScenario();
        var pending = scenario.Submitted(50_000m);
        scenario.WithLockedClaim(ClaimStatus.Withdrawn);

        Assert.True(scenario.Retract(pending.Id).IsSuccess);
    }

    #endregion

    #region RetryPosting tests

    // Spec 11.3: a Failed posting can be queued again with the same key; only the posting state moves.
    [Fact]
    public void RetryPosting_Failed_QueuesAgainWithSameKey()
    {
        var scenario = new ReserveScenario();
        var approved = scenario.Submitted(5_000m);
        MarkPostingFailed(approved);
        scenario.Component.ClearDomainEvents();
        int claimVersion = scenario.Claim.ReserveVersion;

        var result = scenario.Component.RetryPosting(approved.Id, TestData.HandlerId, TestData.Now);

        Assert.True(result.IsSuccess);
        Assert.Equal(PostingStatus.Pending, approved.PostingStatus);
        Assert.Equal(5_000m, scenario.Component.CurrentAmount);
        Assert.Equal(claimVersion, scenario.Claim.ReserveVersion);
        var retried = Assert.IsType<ReserveTransactionPostingRetried>(Assert.Single(scenario.Component.DomainEvents));
        Assert.Equal(approved.IdempotencyKey, retried.IdempotencyKey);
        Assert.Equal(TestData.HandlerId, retried.RequestedByUserId);
    }

    // Only Failed has a retry button: Pending (queued), Posted (done) and NotApplicable (pending approval) can't retry.
    [Theory]
    [InlineData(PostingStatus.Pending)]
    [InlineData(PostingStatus.Posted)]
    [InlineData(PostingStatus.NotApplicable)]
    public void RetryPosting_NotFailed_FailsWithoutEvent(PostingStatus postingStatus)
    {
        var scenario = new ReserveScenario();
        var transaction = postingStatus == PostingStatus.NotApplicable ? scenario.Submitted(50_000m) : scenario.Submitted(5_000m);
        SetPostingStatus(transaction, postingStatus);
        scenario.Component.ClearDomainEvents();

        var result = scenario.Component.RetryPosting(transaction.Id, TestData.HandlerId, TestData.Now);

        Assert.Equal("Reserve.Posting.NotFailed", result.Error.Code);
        Assert.Equal(ErrorType.BusinessRule, result.Error.Type);
        Assert.Equal(postingStatus, transaction.PostingStatus);
        Assert.Empty(scenario.Component.DomainEvents);
    }

    [Fact]
    public void RetryPosting_UnknownTransaction_FailsNotFound()
    {
        var scenario = new ReserveScenario();

        var result = scenario.Component.RetryPosting(Guid.NewGuid(), TestData.HandlerId, TestData.Now);

        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    // The transaction was approved before the claim was locked, so its posting may still be retried.
    [Fact]
    public void RetryPosting_LockedClaim_Succeeds()
    {
        var scenario = new ReserveScenario();
        var approved = scenario.Submitted(5_000m);
        MarkPostingFailed(approved);
        scenario.WithLockedClaim(ClaimStatus.Closed);

        Assert.True(scenario.Component.RetryPosting(approved.Id, TestData.HandlerId, TestData.Now).IsSuccess);
    }

    /// <summary>The GL failure job sets Failed with a conditional update in the database; this does the same in memory.</summary>
    private static void MarkPostingFailed(ReserveTransaction transaction) => SetPostingStatus(transaction, PostingStatus.Failed);

    private static void SetPostingStatus(ReserveTransaction transaction, PostingStatus status) =>
        typeof(ReserveTransaction).GetProperty(nameof(ReserveTransaction.PostingStatus))!.SetValue(transaction, status);

    #endregion
}
