using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Common.Enums;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;

namespace ClaimsModule.Domain.Tests.Reserves;

public class ReserveComponentTests
{
    private static readonly Guid ClaimId = Guid.NewGuid();

    private static ReserveTransaction Append(ReserveComponent component, decimal amount = 5_000m, string reason = "Initial estimate") =>
        component.AppendTransaction(
            ReserveTransactionType.Add, Money.Usd(amount), reason, RequiredAuthority.None, TestData.HandlerId, TestData.Now).Value;

    #region Create tests

    // Spec 9.5: a component starts Active; its balance is the sum of its (so far no) approved transactions.
    [Theory]
    [InlineData(ReserveComponentType.Indemnity)]
    [InlineData(ReserveComponentType.Expense)]
    [InlineData(ReserveComponentType.ALAE)]
    [InlineData(ReserveComponentType.SubrogationRecoverable)]
    public void Create_NewComponent_IsActiveWithZeroBalance(ReserveComponentType type)
    {
        var component = ReserveComponent.Create(ClaimId, type);

        Assert.Equal(ClaimId, component.ClaimId);
        Assert.Equal(type, component.ComponentType);
        Assert.Equal(ReserveComponentStatus.Active, component.Status);
        Assert.Equal(0m, component.CurrentAmount);
        Assert.Empty(component.Transactions);
    }

    // Money convention (decision D3): USD is the default currency.
    [Fact]
    public void Create_WithoutCurrency_UsesUsd()
    {
        var component = ReserveComponent.Create(ClaimId, ReserveComponentType.Indemnity);

        Assert.Equal("USD", component.Currency);
        Assert.Equal(Money.Usd(0m), component.CurrentBalance);
    }

    // Spec 6.2 / BR-R-01: only SubrogationRecoverable may go negative.
    [Theory]
    [InlineData(ReserveComponentType.Indemnity, false)]
    [InlineData(ReserveComponentType.Expense, false)]
    [InlineData(ReserveComponentType.ALAE, false)]
    [InlineData(ReserveComponentType.SubrogationRecoverable, true)]
    public void Create_MayGoNegative_OnlyForSubrogationRecoverable(ReserveComponentType type, bool expected)
    {
        Assert.Equal(expected, ReserveComponent.Create(ClaimId, type).MayGoNegative);
    }

    // Spec 9.5: a component belongs to a claim.
    [Fact]
    public void Create_EmptyClaimId_Throws()
    {
        Assert.Throws<ArgumentException>(() => ReserveComponent.Create(Guid.Empty, ReserveComponentType.Indemnity));
    }

    [Theory]
    [InlineData("usd")]
    [InlineData("US")]
    [InlineData("USDT")]
    [InlineData("")]
    public void Create_InvalidCurrency_Throws(string currency)
    {
        Assert.ThrowsAny<ArgumentException>(() => ReserveComponent.Create(ClaimId, ReserveComponentType.Indemnity, currency));
    }

    #endregion

    #region AppendTransaction tests

    // Spec 9.6: ChangeSequence is monotonically increasing per component; the first is 1.
    [Fact]
    public void AppendTransaction_FirstTransaction_GetsChangeSequenceOne()
    {
        var component = ReserveComponent.Create(ClaimId, ReserveComponentType.Indemnity);

        var transaction = Append(component);

        Assert.Equal(1, transaction.ChangeSequence);
        Assert.Equal(2, component.NextChangeSequence);
    }

    // Spec 9.6: monotonically increasing, no gaps, no repeats.
    [Fact]
    public void AppendTransaction_ThreeTransactions_GetSequencesOneTwoThree()
    {
        var component = ReserveComponent.Create(ClaimId, ReserveComponentType.Expense);

        var sequences = new[] { Append(component), Append(component), Append(component) }.Select(t => t.ChangeSequence);

        Assert.Equal(new[] { 1, 2, 3 }, sequences);
    }

    // BR-R-06 / spec 6.5: idempotency key Reserve:{ReserveId}:Change:{ChangeSequence}.
    [Fact]
    public void AppendTransaction_SetsIdempotencyKeyInSpecFormat()
    {
        var component = ReserveComponent.Create(ClaimId, ReserveComponentType.Indemnity);

        var transaction = Append(component);

        Assert.Equal($"Reserve:{component.Id}:Change:1", transaction.IdempotencyKey);
    }

    // BR-R-06: each transaction has its own key, so each GL posting runs once.
    [Fact]
    public void AppendTransaction_EachTransaction_HasUniqueIdempotencyKey()
    {
        var component = ReserveComponent.Create(ClaimId, ReserveComponentType.Indemnity);

        var keys = Enumerable.Range(0, 5).Select(_ => Append(component).IdempotencyKey).ToList();

        Assert.Equal(keys.Count, keys.Distinct().Count());
    }

    // Spec 6.6: "the current reserve value is the sum of all posted/approved transactions", so a new,
    // not yet approved transaction doesn't change the balance.
    [Fact]
    public void AppendTransaction_NewTransaction_DoesNotChangeCurrentAmount()
    {
        var component = ReserveComponent.Create(ClaimId, ReserveComponentType.Indemnity);

        Append(component, 25_000m);

        Assert.Equal(0m, component.CurrentAmount);
    }

    // Spec 6.6 event sourcing: the transaction keeps the amount, reason and submitter it was created with.
    [Fact]
    public void AppendTransaction_StoresAmountReasonAndSubmitter()
    {
        var component = ReserveComponent.Create(ClaimId, ReserveComponentType.Indemnity);

        var transaction = component.AppendTransaction(
            ReserveTransactionType.Add, Money.Usd(25_000m), "  Contractor quote  ", RequiredAuthority.Supervisor, TestData.HandlerId, TestData.Now).Value;

        Assert.Equal(ReserveTransactionType.Add, transaction.TransactionType);
        Assert.Equal(25_000m, transaction.Amount);
        Assert.Equal("USD", transaction.Currency);
        Assert.Equal("Contractor quote", transaction.ChangeReason);
        Assert.Equal(RequiredAuthority.Supervisor, transaction.RequiredAuthority);
        Assert.Equal(TestData.HandlerId, transaction.SubmittedByUserId);
        Assert.Equal(TestData.Now, transaction.SubmittedAt);
    }

    // Spec 9.6: ClaimId is denormalised onto the transaction.
    [Fact]
    public void AppendTransaction_CopiesComponentAndClaimIds()
    {
        var component = ReserveComponent.Create(ClaimId, ReserveComponentType.ALAE);

        var transaction = Append(component);

        Assert.Equal(component.Id, transaction.ReserveComponentId);
        Assert.Equal(ClaimId, transaction.ClaimId);
    }

    // ARCHITECTURE 4.5: balances are set at approval time; decision B10: nothing to post before approval.
    [Fact]
    public void AppendTransaction_NewTransaction_HasNoBalancesAndNothingToPost()
    {
        var component = ReserveComponent.Create(ClaimId, ReserveComponentType.Indemnity);

        var transaction = Append(component);

        Assert.Null(transaction.PreviousBalance);
        Assert.Null(transaction.NewBalance);
        Assert.Equal(PostingStatus.NotApplicable, transaction.PostingStatus);
        Assert.Null(transaction.PostingJobId);
        Assert.False(transaction.IsApproved);
    }

    // Decision D3: a component holds one currency.
    [Fact]
    public void AppendTransaction_DifferentCurrency_FailsAndConsumesNoSequence()
    {
        var component = ReserveComponent.Create(ClaimId, ReserveComponentType.Indemnity);

        var result = component.AppendTransaction(
            ReserveTransactionType.Add, new Money(5_000m, "EUR"), "Estimate", RequiredAuthority.None, TestData.HandlerId, TestData.Now);

        Assert.True(result.IsFailure);
        Assert.Equal("Reserve.CurrencyMismatch", result.Error.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Empty(component.Transactions);
        Assert.Equal(1, component.NextChangeSequence);
    }

    // Spec 9.6: ChangeReason "why the reserve was changed" is required.
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AppendTransaction_BlankChangeReason_Throws(string reason)
    {
        var component = ReserveComponent.Create(ClaimId, ReserveComponentType.Indemnity);

        Assert.ThrowsAny<ArgumentException>(() => Append(component, reason: reason));
    }

    #endregion
}
