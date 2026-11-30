using System.ComponentModel.DataAnnotations;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

/// <summary>Settings of the in-process Hangfire server (section <c>Hangfire</c>; ARCHITECTURE.md, section 7).</summary>
public sealed class HangfireOptions
{
    public const string SectionName = "Hangfire";

    /// <summary>Two workers are plenty for this load and keep the Basic database (5 DTU) quiet (decisions.md B23).</summary>
    public const int DefaultWorkerCount = 2;

    private const int MinWorkerCount = 1;
    private const int MaxWorkerCount = 20;

    /// <summary>
    /// Runs the Hangfire server and registers the recurring jobs at start-up. The integration tests turn it off, so
    /// they can run each job themselves; jobs are still queued in the database.
    /// </summary>
    public bool ServerEnabled { get; set; } = true;

    [Range(MinWorkerCount, MaxWorkerCount)]
    public int WorkerCount { get; set; } = DefaultWorkerCount;
}
