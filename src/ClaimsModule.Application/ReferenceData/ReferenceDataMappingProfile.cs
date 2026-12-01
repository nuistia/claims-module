using AutoMapper;
using ClaimsModule.Application.ReferenceData.GetCauseOfLossCodes;
using ClaimsModule.Domain.ReferenceData;

using ClaimsModule.Application.Policies;

namespace ClaimsModule.Application.ReferenceData;

/// <summary>Reference data projections for <c>ProjectTo</c>.</summary>
internal sealed class ReferenceDataMappingProfile : Profile
{
    public ReferenceDataMappingProfile()
    {
        CreateMap<Policy, PolicyDto>();
        CreateMap<CauseOfLossCode, CauseOfLossCodeDto>();
    }
}
