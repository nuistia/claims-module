using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;

namespace ClaimsModule.Persistence.Audit;

/// <summary>
/// Adds audit entries to the shared <see cref="ClaimsDbContext"/>; the Unit of Work saves them with the rest of
/// the command (ARCHITECTURE.md, section 4.2). Append-only by design: it only ever calls <c>Add</c>, and the
/// save interceptor and a database trigger refuse updates and deletes (BR-A-01; decisions.md T5).
/// </summary>
internal sealed class AuditLogService : IAuditLogService
{
    private readonly ClaimsDbContext _dbContext;
    private readonly ICurrentUser _currentUser;
    private readonly ICorrelationContext _correlationContext;

    public AuditLogService(ClaimsDbContext dbContext, ICurrentUser currentUser, ICorrelationContext correlationContext)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _correlationContext = correlationContext;
    }

    public void Add(AuditEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        _dbContext.ClaimAuditLog.Add(ClaimAuditLogEntry.Create(
            entry.ClaimId,
            entry.EventType,
            entry.Description,
            entry.OccurredAt.ToUniversalTime(),
            _currentUser.UserId,
            _correlationContext.CorrelationId,
            entry.RelatedEntityId,
            entry.RelatedEntityType,
            entry.OldValue,
            entry.NewValue));
    }
}
