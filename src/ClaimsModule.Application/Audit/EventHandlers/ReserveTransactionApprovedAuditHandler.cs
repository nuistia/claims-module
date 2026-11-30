using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>Writes <c>RESERVE_APPROVED</c> with the balance before and after (spec 14.1).</summary>
internal sealed class ReserveTransactionApprovedAuditHandler : INotificationHandler<ReserveTransactionApproved>
{
    private readonly IAuditLogService _auditLog;

    public ReserveTransactionApprovedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(ReserveTransactionApproved notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(notification.ClaimId, AuditEventTypes.ReserveApproved, "Reserve approved.", notification.OccurredAt)
        {
            RelatedEntityId = notification.TransactionId,
            RelatedEntityType = nameof(ReserveTransaction),
            OldValue = AuditJson.Serialize(new { Balance = notification.NewBalance - notification.Amount }),
            NewValue = AuditJson.Serialize(new { Balance = notification.NewBalance, notification.Amount }),
        });

        return Task.CompletedTask;
    }
}
