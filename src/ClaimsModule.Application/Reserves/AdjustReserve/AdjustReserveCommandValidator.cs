using ClaimsModule.Domain.Reserves;
using FluentValidation;

namespace ClaimsModule.Application.Reserves.AdjustReserve;

internal sealed class AdjustReserveCommandValidator : AbstractValidator<AdjustReserveCommand>
{
    public AdjustReserveCommandValidator()
    {
        RuleFor(c => c.Amount).RequiredAmount();

        RuleFor(c => c.Amount)
            .NotEqual(0m)
            .When(c => c.Amount.HasValue)
            .WithErrorCode(ReserveErrors.AmountMustNotBeZero.Code)
            .WithMessage(ReserveErrors.AmountMustNotBeZero.Description);

        RuleFor(c => c.ChangeReason).ValidChangeReason();
    }
}
