using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace ClaimsModule.API.Auth;

/// <summary>
/// Sign-in for the Hangfire dashboard (decisions.md B23). A browser can't send a Bearer header when it opens
/// <c>/hangfire</c>, so the dashboard also takes the token once in the query string (<c>?access_token=…</c>) and keeps
/// it in an HttpOnly cookie limited to the dashboard path, which the dashboard's own requests then send. The token is
/// validated exactly like a Bearer header, and the endpoint needs a Manager.
/// </summary>
internal static class HangfireDashboard
{
    public const string Path = "/hangfire";
    public const string Title = "ClaimsModule background jobs";
    public const string TokenQueryParameter = "access_token";
    public const string TokenCookie = "claims_hangfire_token";

    /// <summary>JwtBearer <c>OnMessageReceived</c>: on dashboard paths only, read the token from the query or the cookie.</summary>
    public static Task ReadToken(MessageReceivedContext context)
    {
        var request = context.HttpContext.Request;
        if (!request.Path.StartsWithSegments(Path) || request.Headers.Authorization.Count > 0)
        {
            return Task.CompletedTask;
        }

        string? token = request.Query[TokenQueryParameter];
        context.Token = string.IsNullOrEmpty(token) ? request.Cookies[TokenCookie] : token;
        return Task.CompletedTask;
    }

    /// <summary>JwtBearer <c>OnTokenValidated</c>: a valid token from the query string is kept in the dashboard cookie.</summary>
    public static Task KeepTokenInCookie(TokenValidatedContext context)
    {
        var request = context.HttpContext.Request;
        string? token = request.Query[TokenQueryParameter];
        if (!request.Path.StartsWithSegments(Path) || string.IsNullOrEmpty(token))
        {
            return Task.CompletedTask;
        }

        context.HttpContext.Response.Cookies.Append(TokenCookie, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = Path,
            Expires = context.SecurityToken.ValidTo,
        });
        return Task.CompletedTask;
    }
}
