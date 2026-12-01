using ClaimsModule.Application.Abstractions.BackgroundJobs;
using Hangfire;
using Hangfire.SqlServer;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

/// <summary>
/// Hangfire in the API process (ARCHITECTURE.md, section 7): job storage in the application database, in Hangfire's
/// own <c>HangFire</c> schema, which Hangfire creates and upgrades at start-up (decisions.md T8, Z12).
/// </summary>
internal static class HangfireSetup
{
    /// <summary>The same database as Persistence (<c>ConnectionStrings:ClaimsDb</c>), so a job and its data share one store.</summary>
    public const string ConnectionStringName = "ClaimsDb";

    public static IServiceCollection AddBackgroundJobs(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<HangfireOptions>()
            .Bind(configuration.GetSection(HangfireOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHangfire((serviceProvider, config) =>
        {
            string connectionString = serviceProvider.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

            config
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                // Microsoft.Data.SqlClient, as EF Core uses, so the Azure managed-identity connection string works.
                .UseSqlServerStorage(() => new SqlConnection(connectionString), new SqlServerStorageOptions());

            // Hangfire's filter list is static, one per process. A second host in the same process (the integration
            // tests start several) must not add the filter twice, or each failure would be recorded twice.
            if (!GlobalJobFilters.Filters.Any(filter => filter.Instance is GlPostingFailureFilter))
            {
                config.UseFilter(new GlPostingFailureFilter());
            }
        });

        services.AddScoped<BackgroundJobScope>();
        services.AddScoped<IBackgroundJobScheduler, HangfireBackgroundJobScheduler>();
        services.AddScoped<PostGlReserveChangeJob>();
        services.AddScoped<GlPostingFailureJob>();
        services.AddScoped<GlPostingRecoveryJob>();
        services.AddScoped<SlaMonitoringJob>();

        var options = configuration.GetSection(HangfireOptions.SectionName).Get<HangfireOptions>() ?? new HangfireOptions();
        if (options.ServerEnabled)
        {
            services.AddHangfireServer(server => server.WorkerCount = options.WorkerCount);
            services.AddHostedService<RecurringJobsRegistrar>();
        }

        return services;
    }
}
