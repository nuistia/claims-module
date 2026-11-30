using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.API.Auth;

/// <summary>
/// Endpoint-level role checks (spec 3; ARCHITECTURE.md, section 4.8). Amount-level authority (a supervisor up to
/// $100k) depends on the transaction, so it is a domain rule, not a policy.
/// </summary>
internal static class AuthorizationPolicies
{
    /// <summary>Approve or reject reserves (spec 3, 10.2).</summary>
    public const string CanApproveReserves = nameof(CanApproveReserves);

    /// <summary>Set the reserve limit override on a claim (spec 3, BR-R-05): Managers only.</summary>
    public const string CanSetReserveLimitOverride = nameof(CanSetReserveLimitOverride);

    /// <summary>Reopen a closed claim (BR-ST-04).</summary>
    public const string CanReopenClaims = nameof(CanReopenClaims);

    /// <summary>Open the Hangfire dashboard (decisions.md B23): Managers only.</summary>
    public const string CanViewBackgroundJobs = nameof(CanViewBackgroundJobs);

    /// <summary>Supervisor and above; managers inherit supervisor rights (decisions.md D9).</summary>
    public static readonly string[] SupervisorOrAbove = [nameof(UserRole.Supervisor), nameof(UserRole.Manager)];
}
