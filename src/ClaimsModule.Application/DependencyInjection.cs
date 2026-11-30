using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Behaviours;
using ClaimsModule.Application.Documents;
using ClaimsModule.Application.Reserves.GlPosting;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registers MediatR (handlers, domain event handlers, pipeline behaviours), the post-commit handlers, the FluentValidation validators
    /// and the AutoMapper profiles of this assembly. Behaviours run in the order added: logging, then validation,
    /// then the handler.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="autoMapperLicenseKey">
    /// The AutoMapper licence key (<c>AutoMapper:LicenseKey</c>; decisions.md A21). Without one AutoMapper still
    /// works and only logs a licence warning at start-up.
    /// </param>
    public static IServiceCollection AddApplication(this IServiceCollection services, string? autoMapperLicenseKey = null)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(config =>
        {
            config.RegisterServicesFromAssembly(assembly);
            config.AddOpenBehavior(typeof(LoggingBehaviour<,>));
            config.AddOpenBehavior(typeof(ValidationBehaviour<,>));
        });

        // Runs after the Unit of Work commits (ARCHITECTURE.md, section 4.2).
        services.AddScoped<IPostCommitHandler, EnqueueGlPostingAfterCommit>();

        // The uploader's name and download link for document responses.
        services.AddScoped<DocumentLinks>();

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);

        services.AddAutoMapper(config => config.LicenseKey = autoMapperLicenseKey, assembly);

        return services;
    }
}
