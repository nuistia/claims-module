using ClaimsModule.Domain.Claims;
using FluentValidation;

namespace ClaimsModule.Application.Claims.WaiveValidationIssue;

internal sealed class WaiveValidationIssueCommandValidator : AbstractValidator<WaiveValidationIssueCommand>
{
    public WaiveValidationIssueCommandValidator()
    {
        // Same rule as the domain (required, stored trimmed), plus the column's length.
        RuleFor(c => c.Reason)
            .Must(reason => !string.IsNullOrWhiteSpace(reason))
            .WithErrorCode(ClaimErrors.WaiveReasonRequired.Code)
            .WithMessage(ClaimErrors.WaiveReasonRequired.Description)
            .Must(reason => reason is null || reason.Trim().Length <= ClaimValidationIssue.MessageMaxLength)
            .WithErrorCode("Claim.ValidationIssue.WaiveReasonTooLong")
            .WithMessage($"The reason can be at most {ClaimValidationIssue.MessageMaxLength} characters.");
    }
}
