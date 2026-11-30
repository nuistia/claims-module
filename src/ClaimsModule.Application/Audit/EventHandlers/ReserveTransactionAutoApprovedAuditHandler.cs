using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>Writes <c>RESERVE_AUTO_APPROVED</c> with the balance before and after (spec 14.1).</summary>
internal sealed class ReserveTransactionAutoApprovedAuditHandler : INotificationHandler<ReserveTransactionAutoApproved>
{
    private readonly IAuditLogService _auditLog;

    public ReserveTransactionAutoApprovedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(ReserveTransactionAutoApproved notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(
            notification.ClaimId,
            AuditEventTypes.ReserveAutoApproved,
            "Reserve auto-approved within the auto-approval limit.",
            notification.OccurredAt)
        {
            RelatedEntityId = notification.TransactionId,
            RelatedEntityType = nameof(ReserveTransaction),
            OldValue = AuditJson.Serialize(new { Balance = notification.NewBalance - notification.Amount }),
            NewValue = AuditJson.Serialize(new { Balance = notification.NewBalance, notification.Amount }),
        });

        return Task.CompletedTask;
    }
}
