using FluentValidation;

namespace ClaimsModule.Application.ReferenceData.GetCauseOfLossCodes;

internal sealed class GetCauseOfLossCodesQueryValidator : AbstractValidator<GetCauseOfLossCodesQuery>
{
    public GetCauseOfLossCodesQueryValidator() => RuleFor(q => q.PerilCategory).IsInEnum();
}
