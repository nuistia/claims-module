using ClaimsModule.Application.Common;
using FluentValidation;

namespace ClaimsModule.Application.Claims.ListClaims;

internal sealed class ListClaimsQueryValidator : AbstractValidator<ListClaimsQuery>
{
    public const int SearchMaxLength = 255;

    public ListClaimsQueryValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, PagingLimits.MaxPageSize);
        RuleForEach(q => q.Status).IsInEnum();
        RuleFor(q => q.DateTo)
            .GreaterThanOrEqualTo(q => q.DateFrom)
            .When(q => q.DateFrom.HasValue && q.DateTo.HasValue)
            .WithMessage("'Date To' must be on or after 'Date From'.");
        RuleFor(q => q.Search).MaximumLength(SearchMaxLength);
        RuleFor(q => q.AssignedHandler).MaximumLength(SearchMaxLength);
    }
}
