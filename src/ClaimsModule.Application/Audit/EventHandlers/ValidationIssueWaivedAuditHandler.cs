using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>
/// Writes VALIDATION_ISSUE_WAIVED, our addition to spec 14.1: a waived Critical issue no longer blocks
/// Draft → Open, so who waived it and why must be traceable (decisions.md D8).
/// </summary>
internal sealed class ValidationIssueWaivedAuditHandler : INotificationHandler<ValidationIssueWaived>
{
    private readonly IAuditLogService _auditLog;

    public ValidationIssueWaivedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(ValidationIssueWaived notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(
            notification.ClaimId,
            AuditEventTypes.ValidationIssueWaived,
            $"Validation issue {notification.Code} waived.",
            notification.OccurredAt)
        {
            RelatedEntityId = notification.IssueId,
            RelatedEntityType = nameof(ClaimValidationIssue),
            NewValue = AuditJson.Serialize(new { notification.Code, notification.Reason }),
        });

        return Task.CompletedTask;
    }
}
