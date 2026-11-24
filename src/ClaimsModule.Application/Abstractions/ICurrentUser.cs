namespace ClaimsModule.Application.Abstractions;

/// <summary>
/// The user and organisation behind the current request (ARCHITECTURE.md, section 1).
/// Implemented in Infrastructure from the JWT; Persistence uses it for the tenant filter and audit columns.
/// </summary>
public interface ICurrentUser
{
    /// <summary>The acting user, or null for system work such as background jobs.</summary>
    Guid? UserId { get; }

    /// <summary>The tenant every read is filtered by and every new row is stamped with.</summary>
    Guid OrganizationEntityId { get; }
}
