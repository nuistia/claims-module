using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using FluentValidation;

namespace ClaimsModule.Application.Claims.ChangeStatus;

internal sealed class ChangeClaimStatusCommandValidator : AbstractValidator<ChangeClaimStatusCommand>
{
    public ChangeClaimStatusCommandValidator()
    {
        RuleFor(c => c.TargetStatus)
            .NotNull()
            .WithErrorCode("Claim.Status.TargetRequired")
            .WithMessage("Target status is required.")
            .IsInEnum()
            .WithErrorCode("Claim.Status.TargetInvalid")
            .WithMessage("Target status is not a known claim status.");

        // Same rule as the domain (withdraw and reopen need a reason, stored trimmed), plus the column's length.
        RuleFor(c => c.Reason)
            .Must(reason => !string.IsNullOrWhiteSpace(reason))
            .When(c => c.TargetStatus is ClaimStatus.Withdrawn or ClaimStatus.Reopened)
            .WithErrorCode(ClaimErrors.StatusReasonRequired.Code)
            .WithMessage(ClaimErrors.StatusReasonRequired.Description);

        RuleFor(c => c.Reason)
            .Must(reason => reason is null || reason.Trim().Length <= Claim.ClosureReasonMaxLength)
            .WithErrorCode("Claim.Status.ReasonTooLong")
            .WithMessage($"The reason can be at most {Claim.ClosureReasonMaxLength} characters.");
    }
}
