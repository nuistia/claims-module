using ClaimsModule.Application.Claims.CreateClaim;
using FluentValidation;

namespace ClaimsModule.Application.Claims.AddParty;

internal sealed class AddClaimPartyCommandValidator : AbstractValidator<AddClaimPartyCommand>
{
    public AddClaimPartyCommandValidator()
    {
        // The party's own fields are reported without a prefix (FirstName, not Party.FirstName), as at intake.
        RuleFor(c => c.Party).NotNull().SetValidator(new NewClaimPartyValidator()).OverridePropertyName(string.Empty);
    }
}
