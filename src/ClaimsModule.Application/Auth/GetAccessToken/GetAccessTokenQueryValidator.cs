using FluentValidation;

namespace ClaimsModule.Application.Auth.GetAccessToken;

internal sealed class GetAccessTokenQueryValidator : AbstractValidator<GetAccessTokenQuery>
{
    public GetAccessTokenQueryValidator()
    {
        RuleFor(q => q.UserName)
            .NotEmpty()
            .WithErrorCode("Auth.UserName.Required")
            .WithMessage("User name is required.");
    }
}
