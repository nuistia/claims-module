namespace ClaimsModule.Application.Abstractions.BackgroundJobs;

/// <summary>
/// Queues background jobs (ARCHITECTURE.md, section 4.5). Implemented with Hangfire in Infrastructure, so
/// Application doesn't depend on Hangfire. Call it only after the commit: a job queued inside the transaction could
/// run before the commit, or for a change that is rolled back (decisions.md A4).
/// </summary>
public interface IBackgroundJobScheduler
{
    /// <summary>Queues the GL posting job for an approved reserve transaction and returns the job id.</summary>
    string EnqueueGlPosting(GlPostingJobRequest request);
}
