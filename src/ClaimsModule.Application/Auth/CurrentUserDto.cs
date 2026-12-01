using ClaimsModule.Application.Abstractions.Identity;

namespace ClaimsModule.Application.Auth;

public sealed record CurrentUserDto(Guid Id, string UserName, string DisplayName, string Email, string Role)
{
    public static CurrentUserDto From(UserAccount user)
    {
        ArgumentNullException.ThrowIfNull(user);
        return new CurrentUserDto(user.Id, user.UserName, user.DisplayName, user.Email, user.Role.ToString());
    }
}
