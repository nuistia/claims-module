using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Enums;
using ClaimsModule.Domain.Reserves.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>Writes <c>RESERVE_RETRACTED</c> when the submitter withdraws a pending reserve (spec 14.1).</summary>
internal sealed class ReserveTransactionRetractedAuditHandler : INotificationHandler<ReserveTransactionRetracted>
{
    private readonly IAuditLogService _auditLog;

    public ReserveTransactionRetractedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(ReserveTransactionRetracted notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(
            notification.ClaimId, AuditEventTypes.ReserveRetracted, "Pending reserve retracted by its submitter.", notification.OccurredAt)
        {
            RelatedEntityId = notification.TransactionId,
            RelatedEntityType = nameof(ReserveTransaction),
            OldValue = AuditJson.Serialize(new { ApprovalStatus = nameof(ApprovalStatus.PendingApproval), notification.Amount }),
            NewValue = AuditJson.Serialize(new { ApprovalStatus = nameof(ApprovalStatus.Cancelled) }),
        });

        return Task.CompletedTask;
    }
}
