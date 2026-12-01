using ClaimsModule.Domain.Users.Enums;

namespace ClaimsModule.Application.Abstractions.Identity;

/// <summary>
/// A user as sign-in needs it: the <c>AppUser</c> fields plus the organisation, which is a shadow column
/// and so not on the domain entity.
/// </summary>
public sealed record UserAccount(
    Guid Id,
    string UserName,
    string DisplayName,
    string Email,
    UserRole Role,
    bool IsActive,
    Guid OrganizationEntityId);
