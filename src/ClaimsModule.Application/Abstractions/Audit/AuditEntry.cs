namespace ClaimsModule.Application.Abstractions.Audit;

/// <summary>
/// What a caller knows about an audit event. <see cref="IAuditLogService"/> adds who did it and the
/// request's correlation id, so callers can't forget or fake them.
/// </summary>
/// <param name="ClaimId">The claim the entry belongs to.</param>
/// <param name="EventType">One of <c>AuditEventTypes</c>.</param>
/// <param name="Description">A short sentence for the audit tab.</param>
/// <param name="OccurredAt">When it happened, normally the domain event's time.</param>
public sealed record AuditEntry(Guid ClaimId, string EventType, string Description, DateTimeOffset OccurredAt)
{
    /// <summary>The party, issue, reserve transaction or document the entry is about.</summary>
    public Guid? RelatedEntityId { get; init; }

    /// <summary>The related entity's type name, for example <c>ClaimParty</c>.</summary>
    public string? RelatedEntityType { get; init; }

    /// <summary>The previous value as JSON (spec 9.8).</summary>
    public string? OldValue { get; init; }

    /// <summary>The new value as JSON (spec 9.8).</summary>
    public string? NewValue { get; init; }
}
