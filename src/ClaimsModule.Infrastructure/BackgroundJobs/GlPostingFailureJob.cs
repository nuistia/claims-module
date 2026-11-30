using ClaimsModule.Application.Abstractions.BackgroundJobs;
using ClaimsModule.Application.Reserves.GlPosting;
using ClaimsModule.Infrastructure.Correlation;
using MediatR;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

/// <summary>
/// Records a GL posting that failed after all retries: <c>PostingStatus = Failed</c> and <c>GL_POSTING_FAILED</c>
/// (spec 12.1). Queued by <see cref="GlPostingFailureFilter"/>, so the write runs outside Hangfire's own state change
/// and is retried like any job (decisions.md B23).
/// </summary>
public sealed class GlPostingFailureJob
{
    private readonly ISender _sender;
    private readonly BackgroundJobScope _jobScope;
    private readonly CorrelationContext _correlationContext;

    public GlPostingFailureJob(ISender sender, BackgroundJobScope jobScope, CorrelationContext correlationContext)
    {
        _sender = sender;
        _jobScope = jobScope;
        _correlationContext = correlationContext;
    }

    /// <param name="request">The failed posting's arguments.</param>
    /// <param name="failedJobId">The id of the GL posting job that failed.</param>
    /// <param name="reason">Its last exception's message.</param>
    /// <param name="cancellationToken">Cancelled when the server shuts down.</param>
    public async Task ExecuteAsync(GlPostingJobRequest request, string failedJobId, string reason, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        _jobScope.Enter(request.OrganizationEntityId);
        _correlationContext.CorrelationId = request.CorrelationId ?? Guid.NewGuid();

        await _sender.Send(
            new RecordGlPostingFailureCommand(request.ReserveTransactionId, request.ClaimId, request.IdempotencyKey, failedJobId, reason),
            cancellationToken);
    }
}
