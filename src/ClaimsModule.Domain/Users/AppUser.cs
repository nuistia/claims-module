using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Domain.Users;

/// <summary>
/// A seeded mock user (handler, supervisor, manager). Gives names and roles to the user ids
/// stored on claims and reserves, and backs the dev/test token endpoint. Read-only in this module.
/// </summary>
public sealed class AppUser : Entity
{
    private AppUser()
    {
        // For EF Core.
    }

    private AppUser(Guid id, string userName, string displayName, string email, UserRole role)
        : base(id)
    {
        UserName = userName;
        DisplayName = displayName;
        Email = email;
        Role = role;
    }

    public string UserName { get; private set; } = null!;

    public string DisplayName { get; private set; } = null!;

    public string Email { get; private set; } = null!;

    public UserRole Role { get; private set; }

    public bool IsActive { get; private set; } = true;

    /// <summary>Creates a user with a known id, for reference data seeding.</summary>
    public static AppUser Create(Guid id, string userName, string displayName, string email, UserRole role)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        return new AppUser(id, userName, displayName, email, role);
    }

    public bool HasRole(UserRole required) => Role >= required;
}
