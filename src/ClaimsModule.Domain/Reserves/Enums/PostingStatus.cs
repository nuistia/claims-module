namespace ClaimsModule.Domain.Reserves.Enums;

/// <summary>GL posting status of a reserve transaction.</summary>
public enum PostingStatus
{
    /// <summary>
    /// Our addition to the spec's list: the transaction is pending approval, rejected or cancelled,
    /// so nothing should be posted (ARCHITECTURE.md, section 2.4).
    /// </summary>
    NotApplicable,

    /// <summary>Approved and waiting for the GL posting job.</summary>
    Pending,

    Posted,
    Failed,
    Cancelled,
}
