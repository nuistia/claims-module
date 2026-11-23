namespace ClaimsModule.Domain.Reserves.Enums;

public enum ApprovalStatus
{
    AutoApproved,
    PendingApproval,
    Approved,
    Rejected,

    /// <summary>Retracted by the submitter while pending.</summary>
    Cancelled,
}
