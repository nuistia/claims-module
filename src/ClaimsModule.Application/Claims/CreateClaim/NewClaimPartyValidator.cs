using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using FluentValidation;

namespace ClaimsModule.Application.Claims.CreateClaim;

/// <summary>
/// A new party (spec 9.3), used at intake and when a party is added later. Mirrors the domain's own checks in
/// <c>ClaimParty.Create</c>, so a bad party gets a field-keyed 422 instead of a single domain error.
/// </summary>
internal sealed class NewClaimPartyValidator : AbstractValidator<NewClaimParty>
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
