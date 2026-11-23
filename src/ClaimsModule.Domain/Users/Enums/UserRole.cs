namespace ClaimsModule.Domain.Users.Enums;

/// <summary>
/// User roles, ordered by authority: a higher role inherits the rights of every lower one
/// (Manager ⊇ Supervisor ⊇ Handler), so a rights check is <c>role &gt;= required</c>.
/// </summary>
public enum UserRole
{
    Handler = 1,
    Supervisor = 2,
    Manager = 3,
}
