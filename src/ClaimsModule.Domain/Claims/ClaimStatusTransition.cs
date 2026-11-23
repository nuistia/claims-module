using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Domain.Claims;

/// <summary>
/// One allowed status change and the minimum role that may perform it.
/// A row of the seeded <c>ClaimStatusTransitions</c> table (ARCHITECTURE.md, section 4.3).
/// </summary>
public sealed class ClaimStatusTransition : Entity
{
    private ClaimStatusTransition()
    {
        // For EF Core.
    }

    private ClaimStatusTransition(Guid id, ClaimStatus fromStatus, ClaimStatus toStatus, UserRole requiredRole)
        : base(id)
    {
        FromStatus = fromStatus;
        ToStatus = toStatus;
        RequiredRole = requiredRole;
    }

    public ClaimStatus FromStatus { get; private set; }

    public ClaimStatus ToStatus { get; private set; }

    public UserRole RequiredRole { get; private set; }

    /// <summary>Creates a transition with a known id, for reference data seeding.</summary>
    public static ClaimStatusTransition Create(Guid id, ClaimStatus fromStatus, ClaimStatus toStatus, UserRole requiredRole)
    {
        if (fromStatus == toStatus)
        {
            throw new ArgumentException("A transition must change the status.", nameof(toStatus));
        }

        return new ClaimStatusTransition(id, fromStatus, toStatus, requiredRole);
    }
}
