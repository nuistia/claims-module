namespace ClaimsModule.Application.Abstractions.BackgroundJobs;

/// <summary>
/// Reads across every organisation for the recurring jobs, which run without a signed-in user (decisions.md B23).
/// The tenant filter is skipped on purpose; soft-deleted rows are still left out. Each job then does its writes
/// per organisation, with the tenant filter on. Nothing else may use this interface.
/// </summary>
public interface IJobScanReader
{
    /// <summary>
    /// Approved or auto-approved transactions still waiting for GL posting that were approved before
    /// <paramref name="approvedBefore"/>: their job was lost between the commit and the enqueue (ARCHITECTURE.md 4.2).
    /// </summary>
    Task<IReadOnlyList<GlPostingJobRequest>> ListUnpostedTransactionsAsync(
        DateTimeOffset approvedBefore, CancellationToken cancellationToken = default);

    /// <summary>
    /// Draft or Open claims not updated since <paramref name="notUpdatedSince"/> that have no SLA breach entry
    /// since <paramref name="noBreachEntrySince"/> (spec 12.2).
    /// </summary>
    Task<IReadOnlyList<SlaBreachCandidate>> ListSlaBreachCandidatesAsync(
        DateTimeOffset notUpdatedSince, DateTimeOffset noBreachEntrySince, CancellationToken cancellationToken = default);
}

/// <summary>A claim that may be in SLA breach, with its tenant.</summary>
public sealed record SlaBreachCandidate(Guid OrganizationEntityId, Guid ClaimId);
