using ClaimsModule.Domain.Reserves;
using FluentValidation;

namespace ClaimsModule.Application.Reserves.RejectReserve;

internal sealed class RejectReserveCommandValidator : AbstractValidator<RejectReserveCommand>
{
    public RejectReserveCommandValidator()
    {
        // Spec 9.6: the column holds 500 characters; the domain stores the reason trimmed.
        RuleFor(c => c.RejectionReason)
            .Must(reason => !string.IsNullOrWhiteSpace(reason) && reason.Trim().Length <= ReserveTransaction.RejectionReasonMaxLength)
            .WithErrorCode(ReserveErrors.RejectionReasonRequired.Code)
            .WithMessage($"A rejection reason is required, at most {ReserveTransaction.RejectionReasonMaxLength} characters.");
    }
}
