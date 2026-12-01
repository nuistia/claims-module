using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Reserves;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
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

        // BR-C-06 and decisions.md B8: no initial reserve without a policy, even if the UI is bypassed.
        RuleFor(c => c.PolicyId)
            .NotNull()
            .When(c => c.InitialReserve is not null)
            .WithErrorCode(ReserveErrors.PolicyRequired.Code)
            .WithMessage(ReserveErrors.PolicyRequired.Description);

        RuleFor(c => c.InitialReserve).SetValidator(new NewInitialReserveValidator()!);

        RuleForEach(c => c.Parties).SetValidator(new NewClaimPartyValidator());
        RuleForEach(c => c.RiskObjects).SetValidator(new NewRiskObjectValidator());

        // The domain would quietly demote earlier primaries; at intake two primaries is a mistake worth reporting.
        RuleFor(c => c.RiskObjects)
            .Must(riskObjects => riskObjects.Count(r => r.IsPrimary) <= 1)
            .WithErrorCode(ClaimErrorCodes.MoreThanOnePrimaryRiskObject)
            .WithMessage("Only one risk object can be the primary one.");
    }

    /// <summary>Spec 8 reserve rules; the initial reserve is an Add (BR-R-01).</summary>
    private sealed class NewInitialReserveValidator : AbstractValidator<NewInitialReserve>
    {
        public NewInitialReserveValidator()
        {
            RuleFor(r => r.Component).ValidComponent();
            RuleFor(r => r.Amount).RequiredAmount();

            RuleFor(r => r.Amount)
                .GreaterThan(0m)
                .When(r => r.Component != ReserveComponentType.SubrogationRecoverable && r.Amount.HasValue)
                .WithErrorCode(ReserveErrors.AmountMustBePositive.Code)
                .WithMessage(ReserveErrors.AmountMustBePositive.Description);

            RuleFor(r => r.Amount)
                .NotEqual(0m)
                .When(r => r.Amount.HasValue)
                .WithErrorCode(ReserveErrors.AmountMustNotBeZero.Code)
                .WithMessage(ReserveErrors.AmountMustNotBeZero.Description);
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
