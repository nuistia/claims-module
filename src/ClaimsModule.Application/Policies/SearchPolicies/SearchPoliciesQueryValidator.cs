using FluentValidation;

namespace ClaimsModule.Application.Policies.SearchPolicies;

internal sealed class SearchPoliciesQueryValidator : AbstractValidator<SearchPoliciesQuery>
{
    /// <summary>The longest searchable column (ClientName, NVARCHAR(255)).</summary>
    public const int SearchMaxLength = 255;

    public SearchPoliciesQueryValidator() => RuleFor(q => q.Q).MaximumLength(SearchMaxLength);
}
