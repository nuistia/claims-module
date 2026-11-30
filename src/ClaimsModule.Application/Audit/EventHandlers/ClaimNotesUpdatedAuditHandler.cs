using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>Writes CLAIM_NOTES_UPDATED with the old and new text, our addition to spec 14.1 (decisions.md B11).</summary>
internal sealed class ClaimNotesUpdatedAuditHandler : INotificationHandler<ClaimNotesUpdated>
{
    private readonly IAuditLogService _auditLog;

    public ClaimNotesUpdatedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(ClaimNotesUpdated notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(
            notification.ClaimId,
            AuditEventTypes.ClaimNotesUpdated,
            notification.NewNotes is null ? "Claim notes cleared." : "Claim notes updated.",
            notification.OccurredAt)
        {
            OldValue = AuditJson.Serialize(new { Notes = notification.OldNotes }),
            NewValue = AuditJson.Serialize(new { Notes = notification.NewNotes }),
        });

        return Task.CompletedTask;
    }
}
