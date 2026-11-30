using Hangfire;
using Microsoft.Extensions.Hosting;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

/// <summary>
/// Registers the recurring jobs when the app starts (spec 12: "both must be registered on application startup").
/// <c>AddOrUpdate</c> is idempotent, so every start just refreshes the schedule.
/// </summary>
internal sealed class RecurringJobsRegistrar : IHostedService
{
    private readonly IRecurringJobManager _recurringJobs;

    public RecurringJobsRegistrar(IRecurringJobManager recurringJobs)
    {
        _recurringJobs = recurringJobs;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        Register(_recurringJobs);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Times are UTC (Hangfire's default).</summary>
    internal static void Register(IRecurringJobManager recurringJobs)
    {
        recurringJobs.AddOrUpdate<SlaMonitoringJob>(
            SlaMonitoringJob.RecurringJobId, job => job.ExecuteAsync(CancellationToken.None), SlaMonitoringJob.Schedule);
        recurringJobs.AddOrUpdate<GlPostingRecoveryJob>(
            GlPostingRecoveryJob.RecurringJobId, job => job.ExecuteAsync(CancellationToken.None), GlPostingRecoveryJob.Schedule);
    }
}
