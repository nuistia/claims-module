using ClaimsModule.Application.Abstractions.BackgroundJobs;
using Hangfire;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

/// <summary>
/// Recurring job (every 10 minutes) that queues GL posting again for approved transactions still Pending after a
/// grace period. It covers a crash between the commit and the enqueue, which the post-commit enqueue alone can't
/// (ARCHITECTURE.md, section 4.2; decisions.md A4). A duplicate job is harmless: the posting is idempotent.
/// </summary>
[DisableConcurrentExecution(LockTimeoutSeconds)]
public sealed partial class GlPostingRecoveryJob
{
    public const string RecurringJobId = "gl-posting-recovery";

    /// <summary>Every 10 minutes (ARCHITECTURE.md, section 4.2).</summary>
    public const string Schedule = "*/10 * * * *";

    /// <summary>A transaction approved more recently than this may still have its job in the queue.</summary>
    public static readonly TimeSpan GracePeriod = TimeSpan.FromMinutes(10);

    private const int LockTimeoutSeconds = 60;

    private readonly IJobScanReader _scanReader;
    private readonly IBackgroundJobScheduler _scheduler;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<GlPostingRecoveryJob> _logger;

    public GlPostingRecoveryJob(
        IJobScanReader scanReader, IBackgroundJobScheduler scheduler, TimeProvider timeProvider, ILogger<GlPostingRecoveryJob> logger)
    {
        _scanReader = scanReader;
        _scheduler = scheduler;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <returns>The number of postings queued again.</returns>
    public async Task<int> ExecuteAsync(CancellationToken cancellationToken)
    {
        var unposted = await _scanReader.ListUnpostedTransactionsAsync(_timeProvider.GetUtcNow() - GracePeriod, cancellationToken);
        foreach (var request in unposted)
        {
            _scheduler.EnqueueGlPosting(request);
        }

        if (unposted.Count > 0)
        {
            LogRequeued(unposted.Count);
        }

        return unposted.Count;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "GL posting recovery queued {Count} posting(s) again.")]
    private partial void LogRequeued(int count);
}
