using ClaimsModule.Application.Abstractions.BackgroundJobs;
using ClaimsModule.Application.Claims.Sla;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Infrastructure.Correlation;
using Hangfire;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

/// <summary>
/// <c>SlaMonitoringJob</c> (spec 12.2): every 15 minutes, finds Draft and Open claims not updated for 48 hours and
/// writes <c>SLA_BREACH_DETECTED</c>, at most once per claim per 24 hours. The claim is not changed (decisions.md B2).
/// </summary>
/// <remarks>
/// The scan covers every organisation; the entries are then written per organisation, each in its own DI scope with
/// that tenant set (decisions.md B23). One correlation id per run ties the run's entries together.
/// </remarks>
[DisableConcurrentExecution(LockTimeoutSeconds)]
public sealed partial class SlaMonitoringJob
{
    public const string RecurringJobId = "sla-monitoring";

    /// <summary>Spec 12.2: <c>*/15 * * * *</c>.</summary>
    public const string Schedule = "*/15 * * * *";

    private const int LockTimeoutSeconds = 60;

    private readonly IJobScanReader _scanReader;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SlaMonitoringJob> _logger;

    public SlaMonitoringJob(
        IJobScanReader scanReader, IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<SlaMonitoringJob> logger)
    {
        _scanReader = scanReader;
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <returns>The number of breach entries written.</returns>
    public async Task<int> ExecuteAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var candidates = await _scanReader.ListSlaBreachCandidatesAsync(
            now - ClaimSla.BreachAfter, now - ClaimSla.BreachEntryInterval, cancellationToken);

        var runId = Guid.NewGuid();
        int written = 0;
        foreach (var organization in candidates.GroupBy(c => c.OrganizationEntityId))
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<BackgroundJobScope>().Enter(organization.Key);
            scope.ServiceProvider.GetRequiredService<CorrelationContext>().CorrelationId = runId;

            var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(
                new RecordSlaBreachesCommand(organization.Select(c => c.ClaimId).ToList()), cancellationToken);
            written += result.IsSuccess ? result.Value : 0;
        }

        LogFinished(candidates.Count, written);
        return written;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "SLA monitoring found {Candidates} candidate(s) and wrote {Written} breach entries.")]
    private partial void LogFinished(int candidates, int written);
}
