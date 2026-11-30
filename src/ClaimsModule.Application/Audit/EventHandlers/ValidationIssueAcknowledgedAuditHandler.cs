using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>
/// Writes VALIDATION_ISSUE_ACKNOWLEDGED, our addition to spec 14.1: an acknowledged Warning is accepted by a
/// person (BR-C-02), so who accepted it must be traceable (decisions.md B11).
/// </summary>
internal sealed class ValidationIssueAcknowledgedAuditHandler : INotificationHandler<ValidationIssueAcknowledged>
{
    private readonly IAuditLogService _auditLog;

    public ValidationIssueAcknowledgedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(ValidationIssueAcknowledged notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(
            notification.ClaimId,
            AuditEventTypes.ValidationIssueAcknowledged,
            $"Validation warning {notification.Code} acknowledged.",
            notification.OccurredAt)
        {
            RelatedEntityId = notification.IssueId,
            RelatedEntityType = nameof(ClaimValidationIssue),
            NewValue = AuditJson.Serialize(new { notification.Code }),
        });

        return Task.CompletedTask;
    }
}
