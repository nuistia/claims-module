using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>Writes CLAIM_CREATED (spec 14.1; BR-A-02).</summary>
internal sealed class ClaimCreatedAuditHandler : INotificationHandler<ClaimCreated>
{
    private readonly IAuditLogService _auditLog;

    public ClaimCreatedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(ClaimCreated notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(
            notification.ClaimId,
            AuditEventTypes.ClaimCreated,
            $"Claim {notification.ClaimNumber} created.",
            notification.OccurredAt)
        {
            NewValue = AuditJson.Serialize(new { ClaimNumber = notification.ClaimNumber.ToString() }),
        });

        return Task.CompletedTask;
    }
}
