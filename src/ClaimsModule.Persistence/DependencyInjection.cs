using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Application.Abstractions.BackgroundJobs;
using ClaimsModule.Application.Abstractions.Idempotency;
using ClaimsModule.Application.Abstractions.Identity;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Persistence.Audit;
using ClaimsModule.Persistence.BackgroundJobs;
using ClaimsModule.Persistence.ClaimNumbers;
using ClaimsModule.Persistence.Idempotency;
using ClaimsModule.Persistence.Identity;
using ClaimsModule.Persistence.Interceptors;
using ClaimsModule.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ClaimsModule.Persistence;

public static class DependencyInjection
{
    /// <summary>The connection string name in appsettings (<c>ConnectionStrings:ClaimsDb</c>).</summary>
    public const string ConnectionStringName = "ClaimsDb";

    /// <summary>
    /// Registers the DbContext, its read-only view, the Unit of Work, repositories, claim-number generator, audit log service,
    /// user directory, the background jobs' cross-tenant scans and the Idempotency-Key store.
    /// <c>ICurrentUser</c> is registered by Infrastructure, <c>ICorrelationContext</c> by the API and MediatR's
    /// <c>IPublisher</c> by Application.
    /// </summary>
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        string connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<AuditableEntityInterceptor>();

        services.AddDbContext<ClaimsDbContext>((serviceProvider, options) => options
            .UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure())
            .AddInterceptors(serviceProvider.GetRequiredService<AuditableEntityInterceptor>()));

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IClaimNumberGenerator, ClaimNumberGenerator>();
        services.AddScoped<IClaimRepository, ClaimRepository>();
        services.AddScoped<IReserveComponentRepository, ReserveComponentRepository>();
        services.AddScoped<IClaimDocumentRepository, ClaimDocumentRepository>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IUserDirectory, UserDirectory>();
        services.AddScoped<IReadDbContext, ReadDbContext>();
        services.AddScoped<IJobScanReader, JobScanReader>();
        services.AddScoped<IIdempotencyStore, IdempotencyStore>();

        return services;
    }
}
