using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using FluentValidation;

namespace ClaimsModule.Application.Reserves;

/// <summary>Field rules shared by the reserve validators and the FNOL initial reserve (spec 8).</summary>
internal static class ReserveRules
{
    /// <summary>Spec 9.6: <c>DECIMAL(19,4)</c>.</summary>
    private const int MaxAmountDigits = 19;
    private const int MaxAmountDecimals = 4;

    public static IRuleBuilderOptions<T, ReserveComponentType?> ValidComponent<T>(
        this IRuleBuilder<T, ReserveComponentType?> rule) =>
        rule.NotNull().WithErrorCode(ReserveErrorCodes.ComponentInvalid).WithMessage("Invalid reserve component type.")
            .IsInEnum()
            .WithErrorCode(ReserveErrorCodes.ComponentInvalid)
            .WithMessage("Invalid reserve component type.");

    /// <summary>Required, and fits the column. Zero and the sign rules are checked by the caller or the domain.</summary>
    public static IRuleBuilderOptions<T, decimal?> RequiredAmount<T>(this IRuleBuilder<T, decimal?> rule) =>
        rule.NotNull().WithErrorCode(ReserveErrorCodes.AmountRequired).WithMessage("Reserve amount is required.")
            .PrecisionScale(MaxAmountDigits, MaxAmountDecimals, ignoreTrailingZeros: true)
            .WithErrorCode(ReserveErrorCodes.AmountInvalid)
            .WithMessage("Reserve amount can have at most 4 decimal places and 15 digits before the decimal point.");

    /// <summary>Required, at most 500 characters after trimming (spec 9.6).</summary>
    public static IRuleBuilderOptions<T, string?> ValidChangeReason<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(reason => !string.IsNullOrWhiteSpace(reason) && reason.Trim().Length <= ReserveTransaction.ChangeReasonMaxLength)
            .WithErrorCode(ReserveErrors.ChangeReasonRequired.Code)
            .WithMessage($"A change reason is required, at most {ReserveTransaction.ChangeReasonMaxLength} characters.");
}
