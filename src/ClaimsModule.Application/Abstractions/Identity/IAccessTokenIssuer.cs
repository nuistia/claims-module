namespace ClaimsModule.Application.Abstractions.Identity;

/// <summary>Issues a signed JWT for a user (implemented in Infrastructure).</summary>
public interface IAccessTokenIssuer
{
    AccessToken Issue(UserAccount user);
}

/// <summary>A bearer token and the moment it stops being valid.</summary>
public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);
