using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Claims.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>Writes <c>RESERVE_LIMIT_OVERRIDE_SET</c>, an event type added to spec 14.1 (BR-R-05; decisions.md B17).</summary>
internal sealed class ReserveLimitOverrideSetAuditHandler : INotificationHandler<ReserveLimitOverrideSet>
{
    private readonly IAuditLogService _auditLog;

    public ReserveLimitOverrideSetAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(ReserveLimitOverrideSet notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(
            notification.ClaimId,
            AuditEventTypes.ReserveLimitOverrideSet,
            "Reserve limit override set: the claim's reserves may total more than the claim limit.",
            notification.OccurredAt)
        {
            OldValue = AuditJson.Serialize(new { ReserveLimitOverride = false }),
            NewValue = AuditJson.Serialize(new { ReserveLimitOverride = true }),
        });

        return Task.CompletedTask;
    }
}
