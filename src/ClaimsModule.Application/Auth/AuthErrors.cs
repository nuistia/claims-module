using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Application.Auth;

/// <summary>Expected failures of the mock sign-in.</summary>
public static class AuthErrors
{
    public static readonly Error UnknownUser = Error
        .Validation("Auth.User.Unknown", "No active user with this user name.")
        .ForField("UserName");

    public static readonly Error CurrentUserNotFound = Error
        .NotFound("Auth.User.NotFound", "The signed-in user no longer exists.");
}
