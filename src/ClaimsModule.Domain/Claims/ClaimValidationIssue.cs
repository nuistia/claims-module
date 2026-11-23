using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Domain.Claims;

/// <summary>
/// A validation finding stored against a claim, for example "no claimant party" (Critical) or
/// "no policy linked" (Warning). Added beyond the spec's entity list, because BR-C-02 and CC-02
/// need issues to persist with a status.
/// </summary>
public sealed class ClaimValidationIssue : Entity
{
    public const int CodeMaxLength = 50;
    public const int MessageMaxLength = 500;

    private ClaimValidationIssue()
    {
        // For EF Core.
    }

    private ClaimValidationIssue(Guid claimId, string code, ValidationSeverity severity, string message, DateTimeOffset raisedAt)
    {
        ClaimId = claimId;
        Code = code;
        Severity = severity;
        Message = message;
        Status = ValidationIssueStatus.Open;
        RaisedAt = raisedAt;
    }

    public Guid ClaimId { get; private set; }

    /// <summary>A stable code for the rule, for example <see cref="ValidationIssueCodes.NoClaimant"/>.</summary>
    public string Code { get; private set; } = null!;

    public ValidationSeverity Severity { get; private set; }

    public string Message { get; private set; } = null!;

    public ValidationIssueStatus Status { get; private set; }

    public DateTimeOffset RaisedAt { get; private set; }

    public Guid? AcknowledgedByUserId { get; private set; }

    public DateTimeOffset? AcknowledgedAt { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    public Guid? WaivedByUserId { get; private set; }

    public DateTimeOffset? WaivedAt { get; private set; }

    /// <summary>Why the Critical issue was overridden. Required when waiving.</summary>
    public string? WaiveReason { get; private set; }

    /// <summary>True while the issue still blocks or needs attention. Acknowledged, waived and resolved issues are not open.</summary>
    public bool IsOpen => Status == ValidationIssueStatus.Open;

    internal static ClaimValidationIssue Create(
        Guid claimId, string code, ValidationSeverity severity, string message, DateTimeOffset raisedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        return new ClaimValidationIssue(claimId, code, severity, message, raisedAt);
    }

    /// <summary>Clears an open Warning (BR-C-02). A Critical issue must be waived instead.</summary>
    internal Result Acknowledge(Guid userId, DateTimeOffset at)
    {
        if (Severity == ValidationSeverity.Critical)
        {
            return ClaimErrors.CriticalIssueMustBeWaived;
        }

        if (Status != ValidationIssueStatus.Open)
        {
            return ClaimErrors.ValidationIssueNotOpen;
        }

        Status = ValidationIssueStatus.Acknowledged;
        AcknowledgedByUserId = userId;
        AcknowledgedAt = at;
        return Result.Success();
    }

    /// <summary>Overrides an open Critical issue with a reason (spec 4.2, "or all waived").</summary>
    internal Result Waive(Guid userId, string? reason, DateTimeOffset at)
    {
        if (Severity != ValidationSeverity.Critical)
        {
            return ClaimErrors.WarningCannotBeWaived;
        }

        if (Status != ValidationIssueStatus.Open)
        {
            return ClaimErrors.ValidationIssueNotOpen;
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            return ClaimErrors.WaiveReasonRequired;
        }

        Status = ValidationIssueStatus.Waived;
        WaivedByUserId = userId;
        WaivedAt = at;
        WaiveReason = reason.Trim();
        return Result.Success();
    }

    internal void Resolve(DateTimeOffset at)
    {
        if (Status == ValidationIssueStatus.Resolved)
        {
            return;
        }

        Status = ValidationIssueStatus.Resolved;
        ResolvedAt = at;
    }
}
