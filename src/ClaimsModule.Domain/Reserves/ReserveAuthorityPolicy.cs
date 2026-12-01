using ClaimsModule.Domain.Reserves.Enums;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Domain.Reserves;

/// <summary>
/// The reserve authority rules (spec 6.3, BR-R-02, BR-R-05): who must approve a transaction, whether a role covers
/// it, and the cap on a claim's total reserves.
/// </summary>
/// <remarks>
/// The limits are passed in as plain values, so the Domain stays free of configuration code. The API binds them from
/// <c>ReserveAuthority</c> options; <see cref="Default"/> holds the spec's values.
/// </remarks>
public sealed class ReserveAuthorityPolicy
{
    /// <summary>Spec 6.3: transactions up to $10,000 are auto-approved.</summary>
    public const decimal DefaultAutoApprovalLimit = 10_000m;

    /// <summary>Spec 6.3: a Supervisor approves up to $100,000; above it, a Manager.</summary>
    public const decimal DefaultSupervisorLimit = 100_000m;

    /// <summary>BR-R-05: a claim's reserves may total $10,000,000 without the Manager's override.</summary>
    public const decimal DefaultClaimTotalLimit = 10_000_000m;

    /// <summary>The spec's limits.</summary>
    public static readonly ReserveAuthorityPolicy Default = new(DefaultAutoApprovalLimit, DefaultSupervisorLimit, DefaultClaimTotalLimit);

    public ReserveAuthorityPolicy(decimal autoApprovalLimit, decimal supervisorLimit, decimal claimTotalLimit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(autoApprovalLimit);
        ArgumentOutOfRangeException.ThrowIfLessThan(supervisorLimit, autoApprovalLimit);
        ArgumentOutOfRangeException.ThrowIfLessThan(claimTotalLimit, supervisorLimit);

        AutoApprovalLimit = autoApprovalLimit;
        SupervisorLimit = supervisorLimit;
        ClaimTotalLimit = claimTotalLimit;
    }

    /// <summary>Transactions up to this absolute amount are auto-approved.</summary>
    public decimal AutoApprovalLimit { get; }

    /// <summary>Transactions up to this absolute amount need a Supervisor or Manager; above it, a Manager.</summary>
    public decimal SupervisorLimit { get; }

    /// <summary>
    /// The most a claim's approved reserves may total without the Manager's override flag. The total counts
    /// Indemnity, Expense and ALAE; SubrogationRecoverable doesn't reduce it (decisions.md B6).
    /// </summary>
    public decimal ClaimTotalLimit { get; }

    /// <summary>
    /// Who must approve a transaction of this amount. The threshold applies to the transaction, not the running
    /// total (spec 6.3), and to its absolute value, so a decrease needs the same authority as an increase (B5).
    /// </summary>
    public RequiredAuthority RequiredAuthorityFor(decimal amount)
    {
        var size = Math.Abs(amount);
        if (size <= AutoApprovalLimit)
        {
            return RequiredAuthority.None;
        }

        return size <= SupervisorLimit ? RequiredAuthority.Supervisor : RequiredAuthority.Manager;
    }

    /// <summary>True when the role may approve or reject a transaction that needs <paramref name="required"/>.</summary>
    public static bool Covers(UserRole role, RequiredAuthority required) => required switch
    {
        RequiredAuthority.None => true,
        RequiredAuthority.Supervisor => role >= UserRole.Supervisor,
        RequiredAuthority.Manager => role >= UserRole.Manager,
        _ => throw new ArgumentOutOfRangeException(nameof(required), required, "Unknown authority."),
    };

    /// <summary>
    /// True when adding <paramref name="amount"/> to a component of <paramref name="componentType"/> would take the
    /// claim's approved total above <see cref="ClaimTotalLimit"/>. Only increases of a counted component can.
    /// </summary>
    /// <param name="componentType">The component the transaction is on.</param>
    /// <param name="amount">The transaction amount.</param>
    /// <param name="approvedClaimTotal">The claim's approved total now: the balances of its counted components.</param>
    public bool WouldExceedClaimTotal(ReserveComponentType componentType, decimal amount, decimal approvedClaimTotal) =>
        CountsTowardsClaimTotal(componentType) && amount > 0 && approvedClaimTotal + amount > ClaimTotalLimit;

    /// <summary>SubrogationRecoverable is an expected recovery, not money held for the loss, so it isn't counted.</summary>
    public static bool CountsTowardsClaimTotal(ReserveComponentType componentType) =>
        componentType != ReserveComponentType.SubrogationRecoverable;
}
