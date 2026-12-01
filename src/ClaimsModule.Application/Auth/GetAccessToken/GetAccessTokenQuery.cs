using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Auth.GetAccessToken;

/// <summary>Mock sign-in: returns a signed JWT for a seeded user (ARCHITECTURE.md, section 4.8). No password.</summary>
public sealed record GetAccessTokenQuery(string UserName) : IQuery<AccessTokenDto>;

public sealed record AccessTokenDto(string AccessToken, DateTimeOffset ExpiresAt, CurrentUserDto User);
