using ClaimsModule.Application.Reserves.AdjustReserve;
using ClaimsModule.Application.Reserves.RejectReserve;
using ClaimsModule.Application.Reserves.SubmitReserve;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;

namespace ClaimsModule.Application.Tests.Reserves;

/// <summary>Spec 8 reserve field rules on the commands. Balance, authority and claim rules are the domain's.</summary>
public class ReserveValidatorTests
{
    private static readonly Guid ClaimId = Guid.NewGuid();

    #region SubmitReserveCommandValidator tests

    [Fact]
    public void Submit_CompleteAdd_IsValid()
    {
        Assert.True(Validate(Submit(ReserveComponentType.Indemnity, 5_000m)).IsValid);
    }

    // The type defaults to Add when it is left out.
    [Fact]
    public void Submit_TypeLeftOut_IsTreatedAsAdd()
    {
        var command = Submit(ReserveComponentType.Indemnity, -1m, type: null);

        Assert.Equal(ReserveErrors.AmountMustBePositive.Code, SingleErrorCode(command));
    }

    [Fact]
    public void Submit_ComponentMissing_FailsWithSpecMessage()
    {
        var result = Validate(Submit(null, 5_000m));

        var error = Assert.Single(result.Errors);
        Assert.Equal("Invalid reserve component type.", error.ErrorMessage);
    }

    [Fact]
    public void Submit_ComponentOutOfRange_Fails()
    {
        Assert.Equal("Reserve.Component.Invalid", SingleErrorCode(Submit((ReserveComponentType)99, 5_000m)));
    }

    [Fact]
    public void Submit_TransactionTypeOutOfRange_Fails()
    {
        Assert.Equal("Reserve.TransactionType.Invalid", SingleErrorCode(Submit(ReserveComponentType.Expense, 5_000m, (ReserveTransactionType)99)));
    }

    // BR-R-01 boundary values: an Add must be above zero, except on SubrogationRecoverable.
    [Theory]
    [InlineData(ReserveComponentType.Indemnity, -0.0001, false)]
    [InlineData(ReserveComponentType.Indemnity, 0, false)]
    [InlineData(ReserveComponentType.Indemnity, 0.0001, true)]
    [InlineData(ReserveComponentType.Expense, -1, false)]
    [InlineData(ReserveComponentType.ALAE, -1, false)]
    [InlineData(ReserveComponentType.SubrogationRecoverable, -8_000, true)]
    [InlineData(ReserveComponentType.SubrogationRecoverable, 0, false)]
    public void Submit_AddAmount_Boundary(ReserveComponentType component, double amount, bool expectedValid)
    {
        Assert.Equal(expectedValid, Validate(Submit(component, (decimal)amount)).IsValid);
    }

    // Decision B5: an Adjust may be negative (the domain checks the balance), but never zero.
    [Theory]
    [InlineData(-5_000, true)]
    [InlineData(0, false)]
    [InlineData(5_000, true)]
    public void Submit_AdjustAmount_MayBeNegativeNotZero(double amount, bool expectedValid)
    {
        Assert.Equal(expectedValid, Validate(Submit(ReserveComponentType.Indemnity, (decimal)amount, ReserveTransactionType.Adjust)).IsValid);
    }

    [Fact]
    public void Submit_AddWithoutAmount_Fails()
    {
        Assert.Equal("Reserve.Amount.Required", SingleErrorCode(Submit(ReserveComponentType.Indemnity, null)));
    }

    // Spec 9.6: DECIMAL(19,4).
    [Theory]
    [InlineData("0.0001", true)]
    [InlineData("0.00001", false)]
    [InlineData("999999999999999.9999", true)]
    [InlineData("1000000000000000", false)]
    public void Submit_AmountPrecision_Boundary(string amount, bool expectedValid)
    {
        var command = Submit(ReserveComponentType.Indemnity, decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(expectedValid, Validate(command).IsValid);
    }

    // Decision B20: a reversal is for the whole balance, so it takes no amount.
    [Fact]
    public void Submit_ReverseWithoutAmount_IsValid()
    {
        Assert.True(Validate(Submit(ReserveComponentType.Indemnity, null, ReserveTransactionType.Reverse)).IsValid);
    }

    [Fact]
    public void Submit_ReverseWithAmount_Fails()
    {
        Assert.Equal(
            "Reserve.Amount.NotAllowedForReversal",
            SingleErrorCode(Submit(ReserveComponentType.Indemnity, -5_000m, ReserveTransactionType.Reverse)));
    }

    // Spec 9.6: required, NVARCHAR(500); the domain stores it trimmed.
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("x", true)]
    public void Submit_ChangeReasonRequired(string? reason, bool expectedValid)
    {
        Assert.Equal(expectedValid, Validate(Submit(ReserveComponentType.Indemnity, 5_000m, reason: reason)).IsValid);
    }

    [Theory]
    [InlineData(ReserveTransaction.ChangeReasonMaxLength, 0, true)]
    [InlineData(ReserveTransaction.ChangeReasonMaxLength, 2, true)]
    [InlineData(ReserveTransaction.ChangeReasonMaxLength + 1, 0, false)]
    public void Submit_ChangeReasonLength_Boundary(int length, int surroundingSpaces, bool expectedValid)
    {
        var spaces = new string(' ', surroundingSpaces);
        var command = Submit(ReserveComponentType.Indemnity, 5_000m, reason: spaces + new string('r', length) + spaces);

        Assert.Equal(expectedValid, Validate(command).IsValid);
    }

    #endregion

    #region AdjustReserveCommandValidator tests

    [Theory]
    [InlineData(-0.0001, true)]
    [InlineData(0, false)]
    [InlineData(0.0001, true)]
    public void Adjust_Amount_Boundary(double amount, bool expectedValid)
    {
        var command = new AdjustReserveCommand(ClaimId, Guid.NewGuid(), (decimal)amount, "Revised estimate.");

        Assert.Equal(expectedValid, new AdjustReserveCommandValidator().Validate(command).IsValid);
    }

    [Fact]
    public void Adjust_MissingAmountAndReason_FailsBoth()
    {
        var result = new AdjustReserveCommandValidator().Validate(new AdjustReserveCommand(ClaimId, Guid.NewGuid(), null, null));

        Assert.Equal(["Reserve.Amount.Required", ReserveErrors.ChangeReasonRequired.Code], result.Errors.Select(e => e.ErrorCode).Order());
    }

    #endregion

    #region RejectReserveCommandValidator tests

    // BR-R-04: a reason is required; NVARCHAR(500).
    [Theory]
    [InlineData(null, false)]
    [InlineData(" ", false)]
    [InlineData("x", true)]
    public void Reject_ReasonRequired(string? reason, bool expectedValid)
    {
        Assert.Equal(expectedValid, ValidateReject(reason).IsValid);
    }

    [Theory]
    [InlineData(ReserveTransaction.RejectionReasonMaxLength, true)]
    [InlineData(ReserveTransaction.RejectionReasonMaxLength + 1, false)]
    public void Reject_ReasonLength_Boundary(int length, bool expectedValid)
    {
        Assert.Equal(expectedValid, ValidateReject(new string('r', length)).IsValid);
    }

    #endregion

    private static SubmitReserveCommand Submit(
        ReserveComponentType? component,
        decimal? amount,
        ReserveTransactionType? type = ReserveTransactionType.Add,
        string? reason = "Initial estimate.") =>
        new(ClaimId, component, amount, reason, type);

    private static FluentValidation.Results.ValidationResult Validate(SubmitReserveCommand command) =>
        new SubmitReserveCommandValidator().Validate(command);

    private static string SingleErrorCode(SubmitReserveCommand command) => Assert.Single(Validate(command).Errors).ErrorCode;

    private static FluentValidation.Results.ValidationResult ValidateReject(string? reason) =>
        new RejectReserveCommandValidator().Validate(new RejectReserveCommand(ClaimId, Guid.NewGuid(), reason));
}
