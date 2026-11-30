using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>Writes <c>GL_POSTING_RETRY_REQUESTED</c> when a user queues a failed posting again (spec 11.3).</summary>
internal sealed class ReserveTransactionPostingRetriedAuditHandler : INotificationHandler<ReserveTransactionPostingRetried>
{
    private readonly IAuditLogService _auditLog;

    public ReserveTransactionPostingRetriedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(ReserveTransactionPostingRetried notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(
            notification.ClaimId, AuditEventTypes.GlPostingRetryRequested, "GL posting retry requested.", notification.OccurredAt)
        {
            RelatedEntityId = notification.TransactionId,
            RelatedEntityType = nameof(ReserveTransaction),
            NewValue = AuditJson.Serialize(new { notification.IdempotencyKey }),
        });

        return Task.CompletedTask;
    }
}
