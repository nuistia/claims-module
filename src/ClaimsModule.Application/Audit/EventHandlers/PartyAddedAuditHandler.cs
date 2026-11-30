using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>Writes PARTY_ADDED (spec 14.1; BR-A-02).</summary>
internal sealed class PartyAddedAuditHandler : INotificationHandler<PartyAdded>
{
    private readonly IAuditLogService _auditLog;

    public PartyAddedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(PartyAdded notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(
            notification.ClaimId,
            AuditEventTypes.PartyAdded,
            $"{notification.PartyRole} party added.",
            notification.OccurredAt)
        {
            RelatedEntityId = notification.PartyId,
            RelatedEntityType = nameof(ClaimParty),
            NewValue = AuditJson.Serialize(new { PartyRole = notification.PartyRole.ToString() }),
        });

        return Task.CompletedTask;
    }
}
