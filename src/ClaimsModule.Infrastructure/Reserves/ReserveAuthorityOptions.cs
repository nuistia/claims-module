using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Infrastructure.Reserves;

/// <summary>
/// The <c>ReserveAuthority</c> configuration section: the reserve authority limits in US dollars (spec 6.3, BR-R-05).
/// The defaults are the spec's values (the <c>ReserveAuthorityPolicy.Default…</c> constants), so the section is optional.
/// </summary>
public sealed class ReserveAuthorityOptions
{
    public const string SectionName = "ReserveAuthority";

    /// <summary>The start-up error when <see cref="LimitsAreValid"/> fails.</summary>
    public const string InvalidLimitsMessage =
        "ReserveAuthority limits must not be negative and must rise: AutoApprovalLimit <= SupervisorLimit <= ClaimTotalLimit.";

    /// <summary>Transactions up to this absolute amount are auto-approved.</summary>
    public decimal AutoApprovalLimit { get; init; } = ReserveAuthorityPolicy.DefaultAutoApprovalLimit;

    /// <summary>Transactions up to this absolute amount need a Supervisor or Manager; above it, a Manager.</summary>
    public decimal SupervisorLimit { get; init; } = ReserveAuthorityPolicy.DefaultSupervisorLimit;

    /// <summary>The most a claim's reserves may total without the Manager's override flag.</summary>
    public decimal ClaimTotalLimit { get; init; } = ReserveAuthorityPolicy.DefaultClaimTotalLimit;

    /// <summary>The limits are not negative and rise: auto-approval ≤ supervisor ≤ claim total.</summary>
    public bool LimitsAreValid() =>
        AutoApprovalLimit >= decimal.Zero && AutoApprovalLimit <= SupervisorLimit && SupervisorLimit <= ClaimTotalLimit;

    public ReserveAuthorityPolicy ToPolicy() => new(AutoApprovalLimit, SupervisorLimit, ClaimTotalLimit);
}
