using ClaimsModule.Application.Claims.GetClaimDetail;
using ClaimsModule.Application.Common;
using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Claims.GetClaimAuditLog;

/// <summary>One page of a claim's audit log, newest first (spec 10.1 <c>GET /api/claims/{id}/audit</c>, 11.3 tab 5).</summary>
public sealed record GetClaimAuditLogQuery(Guid ClaimId, int Page = 1, int PageSize = PagingLimits.DefaultPageSize)
    : IQuery<PagedResult<AuditEntryDto>>;
