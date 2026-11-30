namespace ClaimsModule.Domain.Audit;

/// <summary>
/// Audit event types (spec 14.1). Constants rather than an enum, so a new event type needs no migration.
/// </summary>
public static class AuditEventTypes
{
    public const int MaxLength = 100;

    public const string ClaimCreated = "CLAIM_CREATED";
    public const string StatusChanged = "STATUS_CHANGED";
    public const string ClaimClosed = "CLAIM_CLOSED";
    public const string ClaimReopened = "CLAIM_REOPENED";
    public const string ValidationIssueAdded = "VALIDATION_ISSUE_ADDED";

    /// <summary>Not in spec 14.1: records who waived a Critical issue and why (decisions.md D8).</summary>
    public const string ValidationIssueWaived = "VALIDATION_ISSUE_WAIVED";
    public const string PartyAdded = "PARTY_ADDED";
    public const string PartyRemoved = "PARTY_REMOVED";
    public const string ReserveCreated = "RESERVE_CREATED";
    public const string ReserveAutoApproved = "RESERVE_AUTO_APPROVED";
    public const string ReserveApproved = "RESERVE_APPROVED";
    public const string ReserveRejected = "RESERVE_REJECTED";
    public const string ReserveRetracted = "RESERVE_RETRACTED";
    public const string ReserveLimitOverrideSet = "RESERVE_LIMIT_OVERRIDE_SET";
    public const string DocumentUploaded = "DOCUMENT_UPLOADED";
    public const string GlPostingSimulated = "GL_POSTING_SIMULATED";
    public const string GlPostingFailed = "GL_POSTING_FAILED";
    public const string SlaBreachDetected = "SLA_BREACH_DETECTED";
}
