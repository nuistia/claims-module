using ClaimsModule.Domain.Common;

namespace ClaimsModule.Domain.Audit;

/// <summary>
/// One entry of the append-only claim audit log (spec 9.8). Never updated or deleted (BR-A-01):
/// it has no methods that change it, and it is written only through <c>IAuditLogService</c>.
/// </summary>
public sealed class ClaimAuditLogEntry : Entity
{
    public const int RelatedEntityTypeMaxLength = 100;

    private ClaimAuditLogEntry()
    {
        // For EF Core.
    }

    private ClaimAuditLogEntry(
        Guid claimId,
        string eventType,
        string description,
        string? oldValue,
        string? newValue,
        Guid? relatedEntityId,
        string? relatedEntityType,
        Guid? correlationId,
        DateTimeOffset createdAt,
        Guid? createdByUserId)
    {
        ClaimId = claimId;
        EventType = eventType;
        Description = description;
        OldValue = oldValue;
        NewValue = newValue;
        RelatedEntityId = relatedEntityId;
        RelatedEntityType = relatedEntityType;
        CorrelationId = correlationId;
        CreatedAt = createdAt;
        CreatedByUserId = createdByUserId;
    }

    public Guid ClaimId { get; private set; }

    /// <summary>One of <see cref="AuditEventTypes"/>.</summary>
    public string EventType { get; private set; } = null!;

    public string Description { get; private set; } = null!;

    /// <summary>The previous value as JSON.</summary>
    public string? OldValue { get; private set; }

    /// <summary>The new value as JSON.</summary>
    public string? NewValue { get; private set; }

    /// <summary>The reserve transaction, document, party and so on that the entry is about.</summary>
    public Guid? RelatedEntityId { get; private set; }

    public string? RelatedEntityType { get; private set; }

    public Guid? CorrelationId { get; private set; }

    /// <summary>
    /// When the event happened. A business column here (shown on the audit tab), so the shared
    /// shadow <c>CreatedAt</c> column is not added to this table again.
    /// </summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>The acting user, or null for a system actor such as a background job.</summary>
    public Guid? CreatedByUserId { get; private set; }

    public static ClaimAuditLogEntry Create(
        Guid claimId,
        string eventType,
        string description,
        DateTimeOffset createdAt,
        Guid? createdByUserId,
        Guid? correlationId,
        Guid? relatedEntityId = null,
        string? relatedEntityType = null,
        string? oldValue = null,
        string? newValue = null)
    {
        if (claimId == Guid.Empty)
        {
            throw new ArgumentException("An audit entry needs a claim.", nameof(claimId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        return new ClaimAuditLogEntry(
            claimId,
            eventType,
            description,
            oldValue,
            newValue,
            relatedEntityId,
            relatedEntityType,
            correlationId,
            createdAt,
            createdByUserId);
    }
}
