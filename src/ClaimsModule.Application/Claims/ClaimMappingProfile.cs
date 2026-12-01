using AutoMapper;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Claims.GetClaimDetail;
using ClaimsModule.Application.Claims.ListClaims;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Claims;

/// <summary>
/// Projections for <c>ProjectTo</c>: AutoMapper turns them into the SELECT list, so every expression here must be
/// one EF Core can translate to SQL. Fields filled after the query are ignored.
/// </summary>
internal sealed class ClaimMappingProfile : Profile
{
    public ClaimMappingProfile()
    {
        // ClaimNumber is stored through a value converter and EF Core can't translate .Value on it. The double cast
        // makes EF Core read the column as it is. It only works inside a query, which is the only place these run.
        CreateMap<Claim, ClaimSummaryDto>()
            .ForMember(d => d.ClaimNumber, o => o.MapFrom(s => (string)(object)s.ClaimNumber))
            .ForMember(d => d.LossDate, o => o.MapFrom(s => s.LossEvent.LossDate))
            .ForMember(d => d.CauseOfLossCode, o => o.MapFrom(s => s.LossEvent.CauseOfLossCode))
            .ForMember(d => d.LastUpdatedAt, o => o.MapFrom(s => EF.Property<DateTimeOffset>(s, AuditColumns.UpdatedAt)))
            .ForMember(d => d.CauseOfLossName, o => o.Ignore())
            .ForMember(d => d.AssignedHandlerName, o => o.Ignore())
            .ForMember(d => d.TotalReserves, o => o.Ignore())
            .ForMember(d => d.IsSlaBreached, o => o.Ignore());

        // Child rows come in the order they were added (sequential ids). Enum columns are stored as strings, so
        // ordering by them in SQL would be alphabetical, not the enum order.
        CreateMap<Claim, ClaimDetailDto>()
            .ForMember(d => d.ClaimNumber, o => o.MapFrom(s => (string)(object)s.ClaimNumber))
            .ForMember(d => d.LastUpdatedAt, o => o.MapFrom(s => EF.Property<DateTimeOffset>(s, AuditColumns.UpdatedAt)))
            .ForMember(d => d.Parties, o => o.MapFrom(s => s.Parties.OrderBy(p => p.Id)))
            .ForMember(d => d.RiskObjects, o => o.MapFrom(s => s.RiskObjects.OrderByDescending(r => r.IsPrimary).ThenBy(r => r.Id)))
            .ForMember(d => d.ValidationIssues, o => o.MapFrom(s => s.ValidationIssues.OrderBy(i => i.RaisedAt).ThenBy(i => i.Id)))
            .ForMember(d => d.AssignedHandlerName, o => o.Ignore())
            .ForMember(d => d.IsSlaBreached, o => o.Ignore())
            .ForMember(d => d.TotalReserves, o => o.Ignore())
            .ForMember(d => d.Reserves, o => o.Ignore())
            .ForMember(d => d.Documents, o => o.Ignore())
            .ForMember(d => d.RecentAuditEntries, o => o.Ignore());

        CreateMap<LossEvent, LossEventDto>()
            .ForMember(d => d.CauseOfLossName, o => o.Ignore());

        // ContactEmail and ContactPhone are flattened from Contact.Email and Contact.Phone by naming convention.
        CreateMap<ClaimParty, ClaimPartyDto>();
        CreateMap<ClaimRiskObject, RiskObjectDto>();
        CreateMap<ClaimValidationIssue, ValidationIssueDto>();

        CreateMap<ReserveComponent, ReserveComponentSummaryDto>()
            .ForMember(d => d.PendingAmount, o => o.MapFrom(s => s.Transactions
                .Where(t => t.ApprovalStatus == ApprovalStatus.PendingApproval)
                .Sum(t => t.Amount)));

        CreateMap<ClaimDocument, ClaimDocumentDto>();
        CreateMap<ClaimAuditLogEntry, AuditEntryDto>()
            .ForMember(d => d.CreatedByName, o => o.Ignore());
    }
}
