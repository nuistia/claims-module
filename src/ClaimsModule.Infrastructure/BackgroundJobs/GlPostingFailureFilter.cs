using ClaimsModule.Application.Abstractions.BackgroundJobs;
using Hangfire;
using Hangfire.States;
using Hangfire.Storage;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

/// <summary>
/// When a <see cref="PostGlReserveChangeJob"/> lands in the Failed state (its retries are used up), queues a
/// <see cref="GlPostingFailureJob"/> to record the failure on the transaction (spec 12.1, failure handling).
/// </summary>
/// <remarks>
/// Hangfire calls this inside its own state-change transaction, so it only queues a job here; the job does the
/// database write with retries of its own (decisions.md B23). Requeuing a Failed job from the dashboard does not post:
/// the transaction is Failed by then, and the retry-posting endpoint is the way to try again.
/// </remarks>
internal sealed class GlPostingFailureFilter : IApplyStateFilter
{
    public void OnStateApplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.NewState is not FailedState failed
            || context.BackgroundJob.Job?.Type != typeof(PostGlReserveChangeJob)
            || context.BackgroundJob.Job.Args.Count == 0
            || context.BackgroundJob.Job.Args[0] is not GlPostingJobRequest request)
        {
            return;
        }

        string failedJobId = context.BackgroundJob.Id;
        string reason = failed.Exception?.Message ?? failed.Reason ?? string.Empty;

        new BackgroundJobClient(context.Storage).Enqueue<GlPostingFailureJob>(
            job => job.ExecuteAsync(request, failedJobId, reason, CancellationToken.None));
    }

    public void OnStateUnapplied(ApplyStateContext context, IWriteOnlyTransaction transaction)
    {
        // Nothing to undo.
    }
}
