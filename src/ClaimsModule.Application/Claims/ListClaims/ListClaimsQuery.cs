using ClaimsModule.Application.Common;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims.Enums;

namespace ClaimsModule.Application.Claims.ListClaims;

/// <summary>
/// The dashboard list (spec 10.1, 11.1). Every filter is optional and they combine with AND.
/// Newest reported claims come first.
/// </summary>
public sealed record ListClaimsQuery : IQuery<PagedResult<ClaimSummaryDto>>
{
    /// <summary>
    /// Any of these statuses (multi-select, <c>?status=Draft&amp;status=Open</c>). Null by default on purpose: MVC
    /// model binding fills an existing collection instead of replacing it, and can't fill an empty array.
    /// </summary>
    public IReadOnlyList<ClaimStatus>? Status { get; init; }

    /// <summary>Loss date from this day (inclusive, UTC).</summary>
    public DateOnly? DateFrom { get; init; }

    /// <summary>Loss date up to and including this day (UTC).</summary>
    public DateOnly? DateTo { get; init; }

    public Guid? AssignedHandlerId { get; init; }

    /// <summary>
    /// Part of the assigned handler's display name. The dashboard's handler text search (spec 11.1); spec 10.1 only
    /// lists <see cref="AssignedHandlerId"/>, so this is an extra parameter (decisions.md F1).
    /// </summary>
    public string? AssignedHandler { get; init; }

    public string? CauseOfLossCode { get; init; }

    public Guid? PolicyId { get; init; }

    /// <summary>Part of a claim number or a client name.</summary>
    public string? Search { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = PagingLimits.DefaultPageSize;
}
