using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Domain.Tests.Reserves;

/// <summary>A claim with a linked policy and one reserve component, with short helpers for the reserve workflow tests.</summary>
internal sealed class ReserveScenario
{
    public const string Reason = "Contractor quote received";

    public ReserveScenario(ReserveComponentType type = ReserveComponentType.Indemnity, bool withPolicy = true)
    {
        Claim = TestData.NewClaim(withPolicy ? TestData.MeridianPolicy() : null);
        Component = ReserveComponent.Create(Claim.Id, type);
    }

    public Claim Claim { get; }

    public ReserveComponent Component { get; }

    public static ReserveAuthorityPolicy Policy => ReserveAuthorityPolicy.Default;

    public Result<ReserveSubmission> Submit(
        decimal amount,
        ReserveTransactionType type = ReserveTransactionType.Add,
        Guid? userId = null,
        decimal approvedClaimTotal = 0m,
        string? reason = Reason) =>
        Component.Submit(Claim, type, Money.Usd(amount), reason, userId ?? TestData.HandlerId, approvedClaimTotal, Policy, TestData.Now);

    public Result<ReserveSubmission> SubmitReversal(Guid? userId = null, decimal approvedClaimTotal = 0m) =>
        Component.SubmitReversal(Claim, Reason, userId ?? TestData.HandlerId, approvedClaimTotal, Policy, TestData.Now);

    /// <summary>Submits and returns the transaction, failing the test if the submission fails.</summary>
    public ReserveTransaction Submitted(decimal amount, ReserveTransactionType type = ReserveTransactionType.Add, Guid? userId = null) =>
        Submit(amount, type, userId).Value.Transaction;

    public Result<ReserveTransaction> Approve(
        Guid transactionId, Guid? approverId = null, UserRole role = UserRole.Manager, decimal approvedClaimTotal = 0m) =>
        Component.Approve(Claim, transactionId, approverId ?? TestData.ManagerId, role, approvedClaimTotal, Policy, TestData.Now);

    public Result<ReserveTransaction> Reject(Guid transactionId, Guid? userId = null, UserRole role = UserRole.Manager, string? reason = "Not supported by the estimate") =>
        Component.Reject(Claim, transactionId, userId ?? TestData.ManagerId, role, reason, TestData.Now);

    public Result<ReserveTransaction> Retract(Guid transactionId, Guid? userId = null) =>
        Component.Retract(Claim, transactionId, userId ?? TestData.HandlerId, TestData.Now);

    /// <summary>Brings the balance to <paramref name="balance"/> with one Add, approved by a Manager when it needs approval.</summary>
    public ReserveScenario WithBalance(decimal balance)
    {
        var transaction = Submitted(balance);
        if (transaction.IsPending)
        {
            Assert.True(Approve(transaction.Id).IsSuccess);
        }

        Assert.Equal(balance, Component.CurrentAmount);
        Component.ClearDomainEvents();
        return this;
    }

    /// <summary>Opens the claim, then moves it to Closed or Withdrawn, so it is locked.</summary>
    public ReserveScenario WithLockedClaim(ClaimStatus lockedStatus)
    {
        TestData.AddPerson(Claim, PartyRole.Claimant);
        Assert.True(Claim.ChangeStatus(ClaimStatus.Open, null, false, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now).IsSuccess);
        Assert.True(Claim.ChangeStatus(lockedStatus, "Settled outside the claim", true, ClaimReserveSummary.None, TestData.HandlerId, TestData.Now).IsSuccess);
        Assert.True(Claim.IsLocked);
        return this;
    }
}
