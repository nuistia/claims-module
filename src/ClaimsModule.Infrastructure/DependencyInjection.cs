using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Identity;
using ClaimsModule.Infrastructure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ClaimsModule.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the clock, the current user (from the JWT) and the token issuer. The JWT options are checked when
    /// the app starts, so a missing or short signing key fails fast instead of on the first sign-in.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();

        return services;
    }
}
