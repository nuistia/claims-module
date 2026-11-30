using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Identity;
using ClaimsModule.Infrastructure.Identity;
using ClaimsModule.Infrastructure.Reserves;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace ClaimsModule.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the clock, the current user (from the JWT), the token issuer and the reserve authority limits. The
    /// options are checked when the app starts, so a missing or short signing key or badly ordered limits fail fast
    /// instead of on the first request.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<ReserveAuthorityOptions>()
            .Bind(configuration.GetSection(ReserveAuthorityOptions.SectionName))
            .Validate(options => options.LimitsAreValid(), ReserveAuthorityOptions.InvalidLimitsMessage)
            .ValidateOnStart();

        // The Domain takes the limits as a plain object (decisions.md B22).
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<ReserveAuthorityOptions>>().Value.ToPolicy());

        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();

        return services;
    }
}
