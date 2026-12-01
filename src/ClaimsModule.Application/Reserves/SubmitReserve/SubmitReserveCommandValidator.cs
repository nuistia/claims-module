using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using FluentValidation;

namespace ClaimsModule.Application.Reserves.SubmitReserve;

/// <summary>Spec 8 reserve field rules. The balance, authority and claim-level rules are the domain's.</summary>
internal sealed class SubmitReserveCommandValidator : AbstractValidator<SubmitReserveCommand>
{
    public SubmitReserveCommandValidator()
    {
        RuleFor(c => c.Component).ValidComponent();

        RuleFor(c => c.TransactionType).IsInEnum()
            .WithErrorCode(ReserveErrorCodes.TransactionTypeInvalid)
            .WithMessage("Invalid reserve transaction type.");

        RuleFor(c => c.Amount).RequiredAmount()
            .When(c => c.TransactionTypeOrDefault != ReserveTransactionType.Reverse);

        // BR-R-01: an Add must be above zero, except on SubrogationRecoverable.
        RuleFor(c => c.Amount)
            .GreaterThan(0m)
            .When(c => c.TransactionTypeOrDefault == ReserveTransactionType.Add
                && c.Component != ReserveComponentType.SubrogationRecoverable
                && c.Amount.HasValue)
            .WithErrorCode(ReserveErrors.AmountMustBePositive.Code)
            .WithMessage(ReserveErrors.AmountMustBePositive.Description);

        RuleFor(c => c.Amount)
            .NotEqual(0m)
            .When(c => c.TransactionTypeOrDefault != ReserveTransactionType.Reverse && c.Amount.HasValue)
            .WithErrorCode(ReserveErrors.AmountMustNotBeZero.Code)
            .WithMessage(ReserveErrors.AmountMustNotBeZero.Description);

        // Decision B20: a reversal is always for the whole balance.
        RuleFor(c => c.Amount)
            .Null()
            .When(c => c.TransactionTypeOrDefault == ReserveTransactionType.Reverse)
            .WithErrorCode(ReserveErrorCodes.AmountNotAllowedForReversal)
            .WithMessage("A reversal takes no amount: it reverses the whole balance.");

        RuleFor(c => c.ChangeReason).ValidChangeReason();
    }
}
