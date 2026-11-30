using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Auth.GetCurrentUser;

/// <summary>The signed-in user, for the frontend's user menu and role switcher.</summary>
public sealed record GetCurrentUserQuery : IQuery<CurrentUserDto>;
