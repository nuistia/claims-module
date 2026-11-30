using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>Writes VALIDATION_ISSUE_ADDED (spec 14.1).</summary>
internal sealed class ValidationIssueRaisedAuditHandler : INotificationHandler<ValidationIssueRaised>
{
    private readonly IAuditLogService _auditLog;

    public ValidationIssueRaisedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(ValidationIssueRaised notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(
            notification.ClaimId,
            AuditEventTypes.ValidationIssueAdded,
            $"{notification.Severity} validation issue {notification.Code} recorded.",
            notification.OccurredAt)
        {
            RelatedEntityId = notification.IssueId,
            RelatedEntityType = nameof(ClaimValidationIssue),
            NewValue = AuditJson.Serialize(new { notification.Code, Severity = notification.Severity.ToString() }),
        });

        return Task.CompletedTask;
    }
}
