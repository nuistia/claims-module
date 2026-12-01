using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Reserves;
using ClaimsModule.Domain.Reserves.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>Writes <c>RESERVE_CREATED</c> for every submitted reserve transaction (spec 14.1; BR-A-02).</summary>
internal sealed class ReserveTransactionSubmittedAuditHandler : INotificationHandler<ReserveTransactionSubmitted>
{
    private readonly IAuditLogService _auditLog;

    public ReserveTransactionSubmittedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(ReserveTransactionSubmitted notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(
            notification.ClaimId,
            AuditEventTypes.ReserveCreated,
            $"{notification.TransactionType} of {notification.Amount:0.00} {notification.Currency} submitted on the {notification.ComponentType} reserve.",
            notification.OccurredAt)
        {
            RelatedEntityId = notification.TransactionId,
            RelatedEntityType = nameof(ReserveTransaction),
            NewValue = AuditJson.Serialize(new
            {
                ComponentType = notification.ComponentType.ToString(),
                TransactionType = notification.TransactionType.ToString(),
                notification.Amount,
                notification.Currency,
                RequiredAuthority = notification.RequiredAuthority.ToString(),
                notification.ExceedsClaimLimit,
            }),
        });

        return Task.CompletedTask;
    }
}
