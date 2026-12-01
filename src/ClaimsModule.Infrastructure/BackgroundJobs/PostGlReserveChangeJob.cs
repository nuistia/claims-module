using ClaimsModule.Application.Abstractions.BackgroundJobs;
using ClaimsModule.Application.Reserves.GlPosting;
using ClaimsModule.Infrastructure.Correlation;
using Hangfire;
using Hangfire.Server;
using MediatR;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Infrastructure.BackgroundJobs;

/// <summary>
/// The GL posting simulation job, named after spec 12.1's <c>PostGLReserveChangeJob</c> (with the code's <c>Gl</c>
/// casing, decisions.md B28). Fire-and-forget, queued after an approval commits. The work is the
/// <see cref="PostGlReserveChangeCommand"/>, which is re-entrant, so running the job twice posts once (BR-R-06).
/// </summary>
/// <remarks>
/// An exception makes Hangfire retry the job. After the last attempt the job is Failed, and
/// <see cref="GlPostingFailureFilter"/> records the failure on the transaction.
/// </remarks>
public sealed partial class PostGlReserveChangeJob
{
    /// <summary>Hangfire's default retry policy, as spec 12.1 asks: 10 attempts with growing delays.</summary>
    public const int RetryAttempts = 10;

    private readonly ISender _sender;
    private readonly BackgroundJobScope _jobScope;
    private readonly CorrelationContext _correlationContext;
    private readonly ILogger<PostGlReserveChangeJob> _logger;

    public PostGlReserveChangeJob(
        ISender sender, BackgroundJobScope jobScope, CorrelationContext correlationContext, ILogger<PostGlReserveChangeJob> logger)
    {
        _sender = sender;
        _jobScope = jobScope;
        _correlationContext = correlationContext;
        _logger = logger;
    }

    /// <param name="request">The transaction to post and its tenant.</param>
    /// <param name="context">Supplied by Hangfire; null when a test runs the job directly.</param>
    /// <param name="cancellationToken">Cancelled when the server shuts down.</param>
    [AutomaticRetry(Attempts = RetryAttempts, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public async Task ExecuteAsync(GlPostingJobRequest request, PerformContext? context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        _jobScope.Enter(request.OrganizationEntityId);
        _correlationContext.CorrelationId = request.CorrelationId ?? Guid.NewGuid();

        var result = await _sender.Send(
            new PostGlReserveChangeCommand(request.ReserveTransactionId, request.ClaimId, request.IdempotencyKey, context?.BackgroundJob.Id),
            cancellationToken);

        // A transaction that doesn't exist won't appear on a retry either, so the job ends instead of failing.
        if (result.IsFailure)
        {
            LogTransactionNotFound(request.IdempotencyKey);
        }
        else if (result.Value)
        {
            LogPosted(request.IdempotencyKey);
        }
        else
        {
            LogNothingToPost(request.IdempotencyKey);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "GL posting simulated for {IdempotencyKey}.")]
    private partial void LogPosted(string idempotencyKey);

    [LoggerMessage(Level = LogLevel.Information, Message = "GL posting skipped for {IdempotencyKey}: already posted or not waiting to post.")]
    private partial void LogNothingToPost(string idempotencyKey);

    [LoggerMessage(Level = LogLevel.Warning, Message = "GL posting skipped for {IdempotencyKey}: the transaction was not found.")]
    private partial void LogTransactionNotFound(string idempotencyKey);
}
