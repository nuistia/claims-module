namespace ClaimsModule.Application.Abstractions.Audit;

/// <summary>
/// The only way to write the claim audit log (spec 14.2; BR-A-01). It can only add entries: there is no
/// update or delete. The entry is added to the current Unit of Work, so it is saved in the same
/// transaction as the change it describes (ARCHITECTURE.md, section 4.2).
/// </summary>
public interface IAuditLogService
{
    /// <summary>Adds an entry stamped with the current user and the request's correlation id.</summary>
    void Add(AuditEntry entry);
}
