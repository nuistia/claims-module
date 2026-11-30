using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims.Events;
using ClaimsModule.Domain.ReferenceData;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>Writes POLICY_LINKED, our addition to spec 14.1 (BR-C-06; decisions.md B11).</summary>
internal sealed class PolicyLinkedAuditHandler : INotificationHandler<PolicyLinked>
{
    private readonly IAuditLogService _auditLog;

    public PolicyLinkedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(PolicyLinked notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(
            notification.ClaimId,
            AuditEventTypes.PolicyLinked,
            $"Policy {notification.PolicyNumber} linked.",
            notification.OccurredAt)
        {
            RelatedEntityId = notification.PolicyId,
            RelatedEntityType = nameof(Policy),
            NewValue = AuditJson.Serialize(new { notification.PolicyNumber }),
        });

        return Task.CompletedTask;
    }
}
