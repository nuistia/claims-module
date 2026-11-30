using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Domain.Claims;

/// <summary>
/// The state machine from spec 4.2, as data. It is the single source for the seeded
/// <c>ClaimStatusTransitions</c> table, so code and data can't drift apart.
/// </summary>
/// <remarks>
/// Handlers may perform every transition except Closed → Reopened, which needs a Supervisor
/// (agreed 2026-11-22, ARCHITECTURE.md section 10, item 3). Guard conditions such as the closure
/// conditions are checked by the aggregate, not stored here.
/// </remarks>
public static class ClaimStatusTransitionRules
{
    public static IReadOnlyList<(ClaimStatus From, ClaimStatus To, UserRole RequiredRole)> All { get; } =
    [
        (ClaimStatus.Draft, ClaimStatus.Open, UserRole.Handler),
        (ClaimStatus.Open, ClaimStatus.UnderInvestigation, UserRole.Handler),
        (ClaimStatus.Open, ClaimStatus.PendingPayment, UserRole.Handler),
        (ClaimStatus.Open, ClaimStatus.Closed, UserRole.Handler),
        (ClaimStatus.Open, ClaimStatus.Withdrawn, UserRole.Handler),
        (ClaimStatus.UnderInvestigation, ClaimStatus.Open, UserRole.Handler),
        (ClaimStatus.UnderInvestigation, ClaimStatus.PendingPayment, UserRole.Handler),
        (ClaimStatus.UnderInvestigation, ClaimStatus.Closed, UserRole.Handler),
        (ClaimStatus.UnderInvestigation, ClaimStatus.Withdrawn, UserRole.Handler),
        (ClaimStatus.PendingPayment, ClaimStatus.Closed, UserRole.Handler),
        (ClaimStatus.Closed, ClaimStatus.Reopened, UserRole.Supervisor),
        (ClaimStatus.Reopened, ClaimStatus.Open, UserRole.Handler),
    ];

    /// <summary>Whether the state machine allows a move from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static bool IsAllowed(ClaimStatus from, ClaimStatus to) => All.Any(t => t.From == from && t.To == to);

    /// <summary>The statuses a claim in <paramref name="from"/> may move to, in the order of the spec's table.</summary>
    public static IReadOnlyList<ClaimStatus> NextStatuses(ClaimStatus from) =>
        All.Where(t => t.From == from).Select(t => t.To).ToList();
}
