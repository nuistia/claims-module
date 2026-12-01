using ClaimsModule.Application.Abstractions.BackgroundJobs;
using Hangfire;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

/// <summary>Queues jobs in Hangfire's SQL storage; a worker picks them up (spec 12.1: <c>BackgroundJob.Enqueue</c>).</summary>
internal sealed class HangfireBackgroundJobScheduler : IBackgroundJobScheduler
{
    private readonly IBackgroundJobClient _client;

    public HangfireBackgroundJobScheduler(IBackgroundJobClient client)
    {
        _client = client;
    }

    // Hangfire fills in the PerformContext and the cancellation token when the job runs.
    public string EnqueueGlPosting(GlPostingJobRequest request) =>
        _client.Enqueue<PostGlReserveChangeJob>(job => job.ExecuteAsync(request, null, CancellationToken.None));
}
