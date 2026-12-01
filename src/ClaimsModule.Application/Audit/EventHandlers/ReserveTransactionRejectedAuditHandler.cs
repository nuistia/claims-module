using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using ClaimsModule.Domain.Reserves.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>Writes <c>RESERVE_REJECTED</c>; as spec 14.1 asks, the old value includes the rejection reason.</summary>
internal sealed class ReserveTransactionRejectedAuditHandler : INotificationHandler<ReserveTransactionRejected>
{
    private readonly IAuditLogService _auditLog;

    public ReserveTransactionRejectedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(ReserveTransactionRejected notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(notification.ClaimId, AuditEventTypes.ReserveRejected, "Reserve rejected.", notification.OccurredAt)
        {
            RelatedEntityId = notification.TransactionId,
            RelatedEntityType = nameof(ReserveTransaction),
            OldValue = AuditJson.Serialize(new
            {
                ApprovalStatus = nameof(ApprovalStatus.PendingApproval),
                notification.Amount,
                RejectionReason = notification.Reason,
            }),
            NewValue = AuditJson.Serialize(new { ApprovalStatus = nameof(ApprovalStatus.Rejected) }),
        });

        return Task.CompletedTask;
    }
}
