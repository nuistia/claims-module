using ClaimsModule.Application.Abstractions.BackgroundJobs;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Reserves.Enums;
using ClaimsModule.Infrastructure.BackgroundJobs;
using ClaimsModule.IntegrationTests.Infrastructure;
using ClaimsModule.Persistence;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.IntegrationTests.BackgroundJobs;

/// <summary>
/// Reads Hangfire's queue and the job results straight from the test database, and runs jobs the way a Hangfire
/// worker does: each in a DI scope of its own. The test host has no Hangfire server.
/// </summary>
internal static class JobTestData
{
    private const string DefaultQueue = "default";

    /// <summary>The GL posting requests waiting in Hangfire's queue.</summary>
    public static IReadOnlyList<GlPostingJobRequest> QueuedGlPostings(this ClaimsApiFactory factory) =>
        QueuedArguments<PostGlReserveChangeJob>(factory).Select(args => (GlPostingJobRequest)args[0]!).ToList();

    /// <summary>The arguments of every queued job of type <typeparamref name="TJob"/>.</summary>
    public static IReadOnlyList<IReadOnlyList<object?>> QueuedArguments<TJob>(this ClaimsApiFactory factory)
    {
        var monitoring = factory.Services.GetRequiredService<JobStorage>().GetMonitoringApi();
        int count = (int)monitoring.EnqueuedCount(DefaultQueue);
        return monitoring.EnqueuedJobs(DefaultQueue, 0, count)
            .Select(job => job.Value.Job)
            .Where(job => job?.Type == typeof(TJob))
            .Select(job => (IReadOnlyList<object?>)job!.Args.ToList())
            .ToList();
    }

    public static async Task RunGlPostingAsync(this ClaimsApiFactory factory, GlPostingJobRequest request)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<PostGlReserveChangeJob>().ExecuteAsync(request, null, default);
    }

    public static async Task<T> RunInScopeAsync<T>(this ClaimsApiFactory factory, Func<IServiceProvider, Task<T>> run)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await run(scope.ServiceProvider);
    }

    /// <summary>Audit entries of one type for a claim, read without the tenant filter.</summary>
    public static Task<List<ClaimAuditLogEntry>> AuditEntriesAsync(this ClaimsApiFactory factory, Guid claimId, string eventType) =>
        factory.RunInScopeAsync(services => services.GetRequiredService<ClaimsDbContext>().ClaimAuditLog
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(e => e.ClaimId == claimId && e.EventType == eventType)
            .OrderBy(e => e.CreatedAt)
            .ToListAsync());

    /// <summary>The posting columns of a transaction, read without the tenant filter.</summary>
    public static Task<PostingRow> PostingAsync(this ClaimsApiFactory factory, Guid transactionId) =>
        factory.RunInScopeAsync(services => services.GetRequiredService<ClaimsDbContext>().ReserveTransactions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(t => t.Id == transactionId)
            .Select(t => new PostingRow(t.PostingStatus, t.PostingJobId, t.PostedAt))
            .SingleAsync());

    /// <summary>Runs SQL against the test database, for setting up times the API can't set (backdated rows).</summary>
    public static Task<int> ExecuteSqlAsync(this ClaimsApiFactory factory, FormattableString sql) =>
        factory.RunInScopeAsync(services => services.GetRequiredService<ClaimsDbContext>().Database.ExecuteSqlInterpolatedAsync(sql));

    internal sealed record PostingRow(PostingStatus Status, string? JobId, DateTimeOffset? PostedAt);
}
