namespace ClaimsModule.Domain.Claims.Enums;

/// <summary>Claim lifecycle statuses (spec 4.1). Stored as strings.</summary>
public enum ClaimStatus
{
    Draft,
    Open,
    UnderInvestigation,
    PendingPayment,
    Closed,
    Reopened,
    Withdrawn,
}
