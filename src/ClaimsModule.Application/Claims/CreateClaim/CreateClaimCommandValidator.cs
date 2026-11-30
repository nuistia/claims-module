using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Claims.CreateClaim;

/// <summary>
/// Field-level FNOL rules (spec 8). A broken rule rejects the request with 422 and nothing is saved
/// (decisions.md B4). State-level findings (no claimant, no policy, loss date outside the policy period,
/// no risk objects) are not errors here: the handler records them as validation issues on the Draft claim.
/// </summary>
internal sealed class CreateClaimCommandValidator : AbstractValidator<CreateClaimCommand>
{
    private const int MaxEstimatedLossDigits = 19;
    private const int MaxEstimatedLossDecimals = 4;

    public CreateClaimCommandValidator(IReadDbContext readDb, TimeProvider timeProvider)
    {
        // BR-C-01 and spec 8: required, and not in the future.
        RuleFor(c => c.LossDate)
            .NotNull().WithErrorCode(ClaimErrorCodes.LossDateRequired).WithMessage("Loss date is required.")
            .Must(lossDate => lossDate <= timeProvider.GetUtcNow())
            .WithErrorCode(ClaimErrorCodes.LossDateInFuture).WithMessage("Loss date cannot be in the future.");

        // BR-C-07: required, at least 20 characters (surrounding spaces don't count).
        RuleFor(c => c.LossDescription)
            .Must(description => description?.Trim().Length >= LossEvent.LossDescriptionMinLength)
            .WithErrorCode(ClaimErrorCodes.LossDescriptionTooShort)
            .WithMessage("Loss description is required and must be at least 20 characters.");

        // BR-C-05: must exist and be active.
        RuleFor(c => c.CauseOfLossCode)
            .MustAsync(async (code, ct) => !string.IsNullOrWhiteSpace(code)
                && await readDb.CauseOfLossCodes.AnyAsync(c => c.Code == code.Trim() && c.IsActive, ct))
            .WithErrorCode(ClaimErrorCodes.CauseOfLossCodeInvalid)
            .WithMessage("Cause of loss code is not recognised or is inactive.");

        // A given policy must exist; leaving it out is allowed and recorded as a Warning (BR-C-06).
        RuleFor(c => c.PolicyId)
            .MustAsync(async (policyId, ct) => await readDb.Policies.AnyAsync(p => p.Id == policyId, ct))
            .When(c => c.PolicyId.HasValue)
            .WithErrorCode(ClaimErrorCodes.PolicyNotFound)
            .WithMessage("Policy not found.");

        // Spec 9.2: DECIMAL(19,4), never negative.
        RuleFor(c => c.EstimatedLossAmount)
            .GreaterThanOrEqualTo(0)
            .PrecisionScale(MaxEstimatedLossDigits, MaxEstimatedLossDecimals, ignoreTrailingZeros: true)
            .WithErrorCode(ClaimErrorCodes.EstimatedLossInvalid)
            .WithMessage("Estimated loss amount must be zero or more, with at most 4 decimal places.");

        RuleFor(c => c.LossLocation).MaximumLength(LossEvent.LossLocationMaxLength).WithErrorCode(ClaimErrorCodes.TooLong);
        RuleFor(c => c.PoliceReportNumber).MaximumLength(LossEvent.PoliceReportNumberMaxLength).WithErrorCode(ClaimErrorCodes.TooLong);
        RuleFor(c => c.Severity).IsInEnum().WithErrorCode(ClaimErrorCodes.InvalidValue);

        RuleForEach(c => c.Parties).SetValidator(new NewClaimPartyValidator());
        RuleForEach(c => c.RiskObjects).SetValidator(new NewRiskObjectValidator());

        // The domain would quietly demote earlier primaries; at intake two primaries is a mistake worth reporting.
        RuleFor(c => c.RiskObjects)
            .Must(riskObjects => riskObjects.Count(r => r.IsPrimary) <= 1)
            .WithErrorCode(ClaimErrorCodes.MoreThanOnePrimaryRiskObject)
            .WithMessage("Only one risk object can be the primary one.");
    }

    /// <summary>Spec 9.3, mirroring the domain's own checks in <c>ClaimParty.Create</c>.</summary>
    private sealed class NewClaimPartyValidator : AbstractValidator<NewClaimParty>
    {
        public NewClaimPartyValidator()
        {
            RuleFor(p => p.Role).IsInEnum().WithErrorCode(ClaimErrorCodes.InvalidValue);
            RuleFor(p => p.Type).IsInEnum().WithErrorCode(ClaimErrorCodes.InvalidValue);

            When(p => p.Type == PartyType.Person, () =>
            {
                RuleFor(p => p.FirstName).NotEmpty().WithErrorCode(ClaimErrorCodes.PartyNameRequired)
                    .WithMessage("First name is required for a person.");
                RuleFor(p => p.LastName).NotEmpty().WithErrorCode(ClaimErrorCodes.PartyNameRequired)
                    .WithMessage("Last name is required for a person.");
            });

            When(p => p.Type == PartyType.Company, () =>
                RuleFor(p => p.CompanyName).NotEmpty().WithErrorCode(ClaimErrorCodes.PartyNameRequired)
                    .WithMessage("Company name is required for a company."));

            RuleFor(p => p.FirstName).MaximumLength(ClaimParty.NameMaxLength).WithErrorCode(ClaimErrorCodes.TooLong);
            RuleFor(p => p.LastName).MaximumLength(ClaimParty.NameMaxLength).WithErrorCode(ClaimErrorCodes.TooLong);
            RuleFor(p => p.CompanyName).MaximumLength(ClaimParty.CompanyNameMaxLength).WithErrorCode(ClaimErrorCodes.TooLong);
            RuleFor(p => p.Email)
                .EmailAddress().WithErrorCode(ClaimErrorCodes.PartyEmailInvalid).WithMessage("Email address is not valid.")
                .MaximumLength(ContactInfo.EmailMaxLength).WithErrorCode(ClaimErrorCodes.TooLong);
            RuleFor(p => p.Phone).MaximumLength(ContactInfo.PhoneMaxLength).WithErrorCode(ClaimErrorCodes.TooLong);
        }
    }

    /// <summary>Spec 9.4.</summary>
    private sealed class NewRiskObjectValidator : AbstractValidator<NewRiskObject>
    {
        public NewRiskObjectValidator()
        {
            RuleFor(r => r.AssetType).IsInEnum().WithErrorCode(ClaimErrorCodes.InvalidValue);
            RuleFor(r => r.AssetDescription)
                .NotEmpty().WithErrorCode(ClaimErrorCodes.RiskObjectDescriptionRequired)
                .WithMessage("Asset description is required.")
                .MaximumLength(ClaimRiskObject.AssetDescriptionMaxLength).WithErrorCode(ClaimErrorCodes.TooLong);
            RuleFor(r => r.AssetReference).MaximumLength(ClaimRiskObject.AssetReferenceMaxLength).WithErrorCode(ClaimErrorCodes.TooLong);
        }
    }
}
