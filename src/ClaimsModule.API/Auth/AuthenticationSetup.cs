using System.Text;
using ClaimsModule.Domain.Users.Enums;
using ClaimsModule.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ClaimsModule.API.Auth;

internal static class AuthenticationSetup
{
    /// <summary>
    /// Standard JwtBearer validation of the tokens issued by <c>POST /api/auth/token</c> (decisions.md A10), and
    /// the authorisation policies. Every endpoint needs a signed-in user unless it says <c>[AllowAnonymous]</c>.
    /// </summary>
    public static IServiceCollection AddClaimsAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Read the Jwt options when the first request arrives, not while the services are being registered,
        // so tests and Azure app settings can supply them.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    NameClaimType = ClaimsModuleClaimTypes.Name,
                    RoleClaimType = ClaimsModuleClaimTypes.Role,
                    ClockSkew = TimeSpan.FromMinutes(1),
                };
                bearer.Events = new JwtBearerEvents
                {
                    OnMessageReceived = HangfireDashboard.ReadToken,
                    OnTokenValidated = HangfireDashboard.KeepTokenInCookie,
                };
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(AuthorizationPolicies.CanApproveReserves, policy => policy.RequireRole(AuthorizationPolicies.SupervisorOrAbove))
            .AddPolicy(AuthorizationPolicies.CanSetReserveLimitOverride, policy => policy.RequireRole(nameof(UserRole.Manager)))
            .AddPolicy(AuthorizationPolicies.CanReopenClaims, policy => policy.RequireRole(AuthorizationPolicies.SupervisorOrAbove))
            .AddPolicy(AuthorizationPolicies.CanViewBackgroundJobs, policy => policy.RequireRole(nameof(UserRole.Manager)));

        return services;
    }
}
