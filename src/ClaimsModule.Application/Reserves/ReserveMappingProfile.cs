using AutoMapper;
using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.Reserves;

/// <summary>Reserve history rows, used both in <c>ProjectTo</c> queries and in memory after a command.</summary>
internal sealed class ReserveMappingProfile : Profile
{
    public ReserveMappingProfile()
    {
        CreateMap<ReserveTransaction, ReserveTransactionDto>()
            .ForMember(d => d.ComponentType, o => o.Ignore())
            .ForMember(d => d.SubmittedByName, o => o.Ignore())
            .ForMember(d => d.ApprovedByName, o => o.Ignore())
            .ForMember(d => d.RejectedByName, o => o.Ignore());
    }
}
