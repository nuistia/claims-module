namespace ClaimsModule.Domain.Claims.Enums;

public enum ValidationIssueStatus
{
    /// <summary>The issue still applies.</summary>
    Open,

    /// <summary>A user has seen a Warning and cleared it (BR-C-02).</summary>
    Acknowledged,

    /// <summary>The cause went away, for example a claimant was added or a policy was linked.</summary>
    Resolved,

    /// <summary>A user has overridden a Critical issue with a reason (spec 4.2, "or all waived").</summary>
    Waived,
}
