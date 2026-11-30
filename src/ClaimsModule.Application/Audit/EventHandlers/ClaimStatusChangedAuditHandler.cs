using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Claims.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>
/// Writes <c>STATUS_CHANGED</c> for every status change (spec 14.1), plus <c>CLAIM_CLOSED</c> or <c>CLAIM_REOPENED</c>
/// with the reason when the claim is closed or reopened.
/// </summary>
internal sealed class ClaimStatusChangedAuditHandler : INotificationHandler<ClaimStatusChanged>
{
    private readonly IAuditLogService _auditLog;

    public ClaimStatusChangedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(ClaimStatusChanged notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(
            notification.ClaimId,
            AuditEventTypes.StatusChanged,
            $"Status changed from {notification.OldStatus} to {notification.NewStatus}.",
            notification.OccurredAt)
        {
            OldValue = AuditJson.Serialize(new { Status = notification.OldStatus.ToString() }),
            NewValue = AuditJson.Serialize(new { Status = notification.NewStatus.ToString(), notification.Reason }),
        });

        var (eventType, description) = notification.NewStatus switch
        {
            ClaimStatus.Closed => (AuditEventTypes.ClaimClosed, "Claim closed."),
            ClaimStatus.Reopened => (AuditEventTypes.ClaimReopened, "Claim reopened."),
            _ => (null, null),
        };

        if (eventType is not null)
        {
            _auditLog.Add(new AuditEntry(notification.ClaimId, eventType, description!, notification.OccurredAt)
            {
                NewValue = AuditJson.Serialize(new { notification.Reason }),
            });
        }

        return Task.CompletedTask;
    }
}
