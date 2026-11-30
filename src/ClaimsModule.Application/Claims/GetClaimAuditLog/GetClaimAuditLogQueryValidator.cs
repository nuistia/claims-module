using ClaimsModule.Application.Common;
using FluentValidation;

namespace ClaimsModule.Application.Claims.GetClaimAuditLog;

internal sealed class GetClaimAuditLogQueryValidator : AbstractValidator<GetClaimAuditLogQuery>
{
    public GetClaimAuditLogQueryValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, PagingLimits.MaxPageSize);
    }
}
