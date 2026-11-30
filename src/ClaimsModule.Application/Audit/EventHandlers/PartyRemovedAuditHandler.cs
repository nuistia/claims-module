using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>Writes PARTY_REMOVED (spec 14.1; BR-A-02).</summary>
internal sealed class PartyRemovedAuditHandler : INotificationHandler<PartyRemoved>
{
    private readonly IAuditLogService _auditLog;

    public PartyRemovedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(PartyRemoved notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(
            notification.ClaimId,
            AuditEventTypes.PartyRemoved,
            $"{notification.PartyRole} party removed.",
            notification.OccurredAt)
        {
            RelatedEntityId = notification.PartyId,
            RelatedEntityType = nameof(ClaimParty),
            OldValue = AuditJson.Serialize(new { PartyRole = notification.PartyRole.ToString(), IsActive = true }),
            NewValue = AuditJson.Serialize(new { PartyRole = notification.PartyRole.ToString(), IsActive = false }),
        });

        return Task.CompletedTask;
    }
}
