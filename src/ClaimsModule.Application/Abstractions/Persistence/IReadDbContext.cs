using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.ReferenceData;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Users;

namespace ClaimsModule.Application.Abstractions.Persistence;

/// <summary>
/// The read side of CQRS (ARCHITECTURE.md, section 4.1; decisions.md A3): no-tracking queries for the query
/// handlers, usually shaped with AutoMapper <c>ProjectTo</c>. The global filters (soft delete, tenant) apply.
/// Commands use repositories and the Unit of Work instead.
/// </summary>
public interface IReadDbContext
{
    IQueryable<Claim> Claims { get; }

    IQueryable<ReserveComponent> ReserveComponents { get; }

    IQueryable<ClaimDocument> ClaimDocuments { get; }

    IQueryable<ClaimAuditLogEntry> ClaimAuditLog { get; }

    IQueryable<Policy> Policies { get; }

    IQueryable<CauseOfLossCode> CauseOfLossCodes { get; }

    IQueryable<ClaimStatusTransition> ClaimStatusTransitions { get; }

    IQueryable<AppUser> AppUsers { get; }
}
