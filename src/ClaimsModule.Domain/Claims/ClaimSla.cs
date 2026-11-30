using ClaimsModule.Domain.Claims.Enums;

namespace ClaimsModule.Domain.Claims;

/// <summary>
/// The SLA rule of spec 12.2: a Draft or Open claim not updated for more than 48 hours is in breach.
/// "Breached" is derived from status and <c>UpdatedAt</c>, never stored, because storing it would update the claim
/// and reset the clock it measures (decisions.md B2). Used by the claim queries and the SLA monitoring job.
/// </summary>
public static class ClaimSla
{
    public static readonly TimeSpan BreachAfter = TimeSpan.FromHours(48);

    /// <summary>At most one <c>SLA_BREACH_DETECTED</c> entry per claim in this period (spec 12.2, idempotency).</summary>
    public static readonly TimeSpan BreachEntryInterval = TimeSpan.FromHours(24);

    /// <summary>Only Draft and Open claims are watched (spec 12.2).</summary>
    public static bool AppliesTo(ClaimStatus status) => status is ClaimStatus.Draft or ClaimStatus.Open;

    /// <summary>True when the claim is watched and its last update is more than 48 hours before <paramref name="now"/>.</summary>
    public static bool IsBreached(ClaimStatus status, DateTimeOffset lastUpdatedAt, DateTimeOffset now) =>
        AppliesTo(status) && lastUpdatedAt < now - BreachAfter;
}
