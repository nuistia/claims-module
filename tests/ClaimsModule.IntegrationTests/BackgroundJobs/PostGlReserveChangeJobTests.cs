using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClaimsModule.API.Correlation;
using ClaimsModule.Application.Abstractions.BackgroundJobs;
using ClaimsModule.Application.Reserves.GlPosting;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Reserves.Enums;
using ClaimsModule.Infrastructure.BackgroundJobs;
using ClaimsModule.IntegrationTests.Claims;
using ClaimsModule.IntegrationTests.Infrastructure;
using Hangfire;
using Hangfire.States;
using Hangfire.Storage;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.IntegrationTests.BackgroundJobs;

/// <summary>
/// The GL posting simulation job against a real database and Hangfire storage (spec 6.5, 12.1; BR-R-02, BR-R-06):
/// queued only after approval, posts once however often it runs, records a failure after its retries, and can be
/// retried from the API (spec 11.3). The recovery job queues postings lost between commit and enqueue.
/// </summary>
[Collection(ApiTestGroup.Name)]
public class PostGlReserveChangeJobTests
{
    private const string Journal =
        "Simulated GL posting: DR Change in Outstanding Reserves / CR Outstanding Loss Reserves, Amount = 4,000.00 USD.";

    private const int ParallelRuns = 5;
    private const string JobId = "4711";

    /// <summary>The job parameter in which Hangfire's AutomaticRetry counts attempts.</summary>
    private const string RetryCountParameter = "RetryCount";

    private readonly ClaimsApiFactory _factory;

    public PostGlReserveChangeJobTests(ClaimsApiFactory factory)
    {
        _factory = factory;
    }

    #region Enqueue tests

    // Spec 6.3: auto-approved → posting queued at once, with the spec's input, the tenant and the request's correlation id.
    [Fact]
    public async Task Submit_AutoApproved_QueuesPostingAfterCommit()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        var correlationId = Guid.NewGuid();

        var (transactionId, key) = await SubmitAsync(handler, claimId, 4_000m, correlationId);

        var request = Assert.Single(_factory.QueuedGlPostings(), r => r.ReserveTransactionId == transactionId);
        Assert.Equal(claimId, request.ClaimId);
        Assert.Equal(key, request.IdempotencyKey);
        Assert.Equal(correlationId, request.CorrelationId);
        Assert.NotEqual(Guid.Empty, request.OrganizationEntityId);
    }

    // BR-R-02 / spec 6.4 step 6: no posting while pending; step 8: queued on approval.
    [Fact]
    public async Task Submit_AboveAutoApproval_QueuesPostingOnlyAfterApproval()
    {
        using var handler = await SignInAsync("handler");
        using var supervisor = await SignInAsync("supervisor");
        var claimId = await CreateClaimWithPolicyAsync(handler);

        var (transactionId, _) = await SubmitAsync(handler, claimId, 10_000.01m);
        Assert.DoesNotContain(_factory.QueuedGlPostings(), r => r.ReserveTransactionId == transactionId);

        using var approved = await supervisor.PostAsync($"/api/claims/{claimId}/reserves/{transactionId}/approve", null);

        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        Assert.Single(_factory.QueuedGlPostings(), r => r.ReserveTransactionId == transactionId);
    }

    #endregion

    #region ExecuteAsync tests

    // Spec 12.1 behaviour: GL_POSTING_SIMULATED with the journal, PostingStatus = Posted; the entry carries the
    // approving request's correlation id and no user (system work).
    [Fact]
    public async Task ExecuteAsync_Pending_PostsAndWritesJournalEntry()
    {
        var (claimId, transactionId, request) = await AutoApprovedPostingAsync();

        await _factory.RunGlPostingAsync(request);

        var posting = await _factory.PostingAsync(transactionId);
        Assert.Equal(PostingStatus.Posted, posting.Status);
        Assert.NotNull(posting.PostedAt);
        var entry = Assert.Single(await _factory.AuditEntriesAsync(claimId, AuditEventTypes.GlPostingSimulated));
        Assert.Equal(Journal, entry.Description);
        Assert.Equal(transactionId, entry.RelatedEntityId);
        Assert.Equal(request.CorrelationId, entry.CorrelationId);
        Assert.Null(entry.CreatedByUserId);
        var journal = JsonDocument.Parse(entry.NewValue!).RootElement;
        Assert.Equal(request.IdempotencyKey, journal.GetProperty("idempotencyKey").GetString());
        Assert.Equal(4_000m, journal.GetProperty("journal").GetProperty("amount").GetDecimal());
    }

    // BR-R-06: executing the job twice produces no duplicate audit entries.
    [Fact]
    public async Task ExecuteAsync_Twice_PostsOnce()
    {
        var (claimId, _, request) = await AutoApprovedPostingAsync();

        await _factory.RunGlPostingAsync(request);
        await _factory.RunGlPostingAsync(request);

        Assert.Single(await _factory.AuditEntriesAsync(claimId, AuditEventTypes.GlPostingSimulated));
    }

    // BR-R-06 under a race: the conditional update lets only one of the parallel runs post (decisions.md A6).
    [Fact]
    public async Task ExecuteAsync_ParallelRuns_PostOnce()
    {
        var (claimId, transactionId, request) = await AutoApprovedPostingAsync();

        await Task.WhenAll(Enumerable.Range(0, ParallelRuns).Select(_ => _factory.RunGlPostingAsync(request)));

        Assert.Single(await _factory.AuditEntriesAsync(claimId, AuditEventTypes.GlPostingSimulated));
        Assert.Equal(PostingStatus.Posted, (await _factory.PostingAsync(transactionId)).Status);
    }

    // Spec 12.1: PostingJobId holds the Hangfire job id.
    [Fact]
    public async Task PostCommand_WithJobId_StoresJobId()
    {
        var (_, transactionId, request) = await AutoApprovedPostingAsync();

        await RunInJobScopeAsync(request, sender => sender.Send(
            new PostGlReserveChangeCommand(request.ReserveTransactionId, request.ClaimId, request.IdempotencyKey, JobId)));

        Assert.Equal(JobId, (await _factory.PostingAsync(transactionId)).JobId);
    }

    // A pending (unapproved) transaction is never posted, even if a job for it ran (BR-R-02).
    [Fact]
    public async Task ExecuteAsync_PendingApproval_PostsNothing()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);
        var (_, _, template) = await AutoApprovedPostingAsync(handler);
        var (transactionId, key) = await SubmitAsync(handler, claimId, 50_000m);
        var request = template with { ReserveTransactionId = transactionId, ClaimId = claimId, IdempotencyKey = key };

        await _factory.RunGlPostingAsync(request);

        Assert.Equal(PostingStatus.NotApplicable, (await _factory.PostingAsync(transactionId)).Status);
        Assert.Empty(await _factory.AuditEntriesAsync(claimId, AuditEventTypes.GlPostingSimulated));
    }

    #endregion

    #region Failure tests

    // Spec 12.1 failure handling: Hangfire retries a failing job (the default policy) and records nothing yet.
    [Theory]
    [InlineData(0)]
    [InlineData(PostGlReserveChangeJob.RetryAttempts - 1)]
    public async Task Failure_RetriesLeft_SchedulesRetryWithoutFailureJob(int retriesSoFar)
    {
        var (_, transactionId, request) = await AutoApprovedPostingAsync();

        string state = FailPostingJob(request, retriesSoFar);

        Assert.Equal(ScheduledState.StateName, state);
        Assert.DoesNotContain(
            _factory.QueuedArguments<GlPostingFailureJob>(), args => ((GlPostingJobRequest)args[0]!).ReserveTransactionId == transactionId);
    }

    // Spec 12.1: after all retries the job is Failed, and a failure job is queued for that posting.
    [Fact]
    public async Task Failure_RetriesExhausted_QueuesFailureJob()
    {
        var (_, transactionId, request) = await AutoApprovedPostingAsync();

        string state = FailPostingJob(request, PostGlReserveChangeJob.RetryAttempts);

        Assert.Equal(FailedState.StateName, state);
        var failure = Assert.Single(
            _factory.QueuedArguments<GlPostingFailureJob>(),
            args => ((GlPostingJobRequest)args[0]!).ReserveTransactionId == transactionId);
        Assert.Equal("GL unavailable", failure[2]);
    }

    // Spec 12.1: after all retries, PostingStatus = Failed and GL_POSTING_FAILED with the reason; once only.
    [Fact]
    public async Task FailureJob_Twice_MarksFailedAndAuditsOnce()
    {
        var (claimId, transactionId, request) = await AutoApprovedPostingAsync();

        await RunFailureJobAsync(request, "GL unavailable");
        await RunFailureJobAsync(request, "GL unavailable");

        Assert.Equal(PostingStatus.Failed, (await _factory.PostingAsync(transactionId)).Status);
        var entry = Assert.Single(await _factory.AuditEntriesAsync(claimId, AuditEventTypes.GlPostingFailed));
        Assert.Equal("GL unavailable", JsonDocument.Parse(entry.NewValue!).RootElement.GetProperty("reason").GetString());
    }

    // A posting that already succeeded is never turned into a failure.
    [Fact]
    public async Task FailureJob_AfterPosted_ChangesNothing()
    {
        var (claimId, transactionId, request) = await AutoApprovedPostingAsync();
        await _factory.RunGlPostingAsync(request);

        await RunFailureJobAsync(request, "late failure");

        Assert.Equal(PostingStatus.Posted, (await _factory.PostingAsync(transactionId)).Status);
        Assert.Empty(await _factory.AuditEntriesAsync(claimId, AuditEventTypes.GlPostingFailed));
    }

    #endregion

    #region RetryPosting tests

    // Spec 11.3: retry on a Failed posting → Pending, audited, queued again with the same key, then posts.
    [Fact]
    public async Task RetryPosting_Failed_QueuesAgainAndPosts()
    {
        using var handler = await SignInAsync("handler");
        var (claimId, transactionId, request) = await AutoApprovedPostingAsync(handler);
        await RunFailureJobAsync(request, "GL unavailable");

        using var response = await handler.PostAsync($"/api/claims/{claimId}/reserves/{transactionId}/retry-posting", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Pending", (await response.ReadJsonAsync()).GetProperty("postingStatus").GetString());
        Assert.Single(await _factory.AuditEntriesAsync(claimId, AuditEventTypes.GlPostingRetryRequested));
        Assert.Equal(2, _factory.QueuedGlPostings().Count(r => r.ReserveTransactionId == transactionId));

        await _factory.RunGlPostingAsync(request);
        Assert.Equal(PostingStatus.Posted, (await _factory.PostingAsync(transactionId)).Status);
    }

    [Fact]
    public async Task RetryPosting_NotFailed_Returns422()
    {
        using var handler = await SignInAsync("handler");
        var (claimId, transactionId, _) = await AutoApprovedPostingAsync(handler);

        using var response = await handler.PostAsync($"/api/claims/{claimId}/reserves/{transactionId}/retry-posting", null);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        Assert.Equal("Only a failed GL posting can be retried.", errors.GetProperty("Reserve.Posting.NotFailed")[0].GetString());
    }

    [Fact]
    public async Task RetryPosting_UnknownTransaction_Returns404()
    {
        using var handler = await SignInAsync("handler");
        var claimId = await CreateClaimWithPolicyAsync(handler);

        using var response = await handler.PostAsync($"/api/claims/{claimId}/reserves/{Guid.NewGuid()}/retry-posting", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    #endregion

    #region GlPostingRecoveryJob tests

    // ARCHITECTURE 4.2: an approved transaction still Pending after the grace period is queued again, without a
    // correlation id (no request); one inside the grace period is left alone.
    [Fact]
    public async Task RecoveryJob_PendingPastGracePeriod_QueuesAgain()
    {
        var (_, staleId, _) = await AutoApprovedPostingAsync();
        var (_, freshId, _) = await AutoApprovedPostingAsync();
        var approvedAt = DateTimeOffset.UtcNow - GlPostingRecoveryJob.GracePeriod - TimeSpan.FromMinutes(1);
        await _factory.ExecuteSqlAsync($"UPDATE ReserveHistory SET ApprovedAt = {approvedAt} WHERE ReserveHistoryId = {staleId}");

        int queued = await _factory.RunInScopeAsync(services => services.GetRequiredService<GlPostingRecoveryJob>().ExecuteAsync(default));

        Assert.True(queued >= 1);
        Assert.Contains(_factory.QueuedGlPostings(), r => r.ReserveTransactionId == staleId && r.CorrelationId is null);
        Assert.Single(_factory.QueuedGlPostings(), r => r.ReserveTransactionId == freshId);
    }

    #endregion

    #region RecurringJobsRegistrar tests

    // Spec 12: both recurring jobs registered at start-up; the SLA job every 15 minutes.
    [Fact]
    public void Register_AddsSlaAndRecoveryJobs()
    {
        RecurringJobsRegistrar.Register(_factory.Services.GetRequiredService<IRecurringJobManager>());

        using var connection = _factory.Services.GetRequiredService<JobStorage>().GetConnection();
        var jobs = connection.GetRecurringJobs().ToDictionary(j => j.Id, j => j.Cron);
        Assert.Equal("*/15 * * * *", jobs[SlaMonitoringJob.RecurringJobId]);
        Assert.Equal("*/10 * * * *", jobs[GlPostingRecoveryJob.RecurringJobId]);
    }

    #endregion

    private Task<HttpClient> SignInAsync(string userName) => _factory.CreateClient().SignInAsAsync(userName);

    private static async Task<Guid> CreateClaimWithPolicyAsync(HttpClient client)
    {
        var body = ClaimRequests.ValidBody(await client.PolicyIdAsync(ClaimRequests.MeridianPolicyNumber));
        return (await client.CreateClaimAsync(body)).GetProperty("id").GetGuid();
    }

    private static async Task<(Guid TransactionId, string IdempotencyKey)> SubmitAsync(
        HttpClient client, Guid claimId, decimal amount, Guid? correlationId = null)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, $"/api/claims/{claimId}/reserves")
        {
            Content = JsonContent.Create(new { component = "Indemnity", amount, changeReason = "Estimate from the adjuster." }),
        };
        if (correlationId is { } id)
        {
            message.Headers.Add(CorrelationIdMiddleware.HeaderName, id.ToString());
        }

        using var response = await client.SendAsync(message);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var transaction = (await response.ReadJsonAsync()).GetProperty("transaction");
        return (transaction.GetProperty("id").GetGuid(), transaction.GetProperty("idempotencyKey").GetString()!);
    }

    /// <summary>A claim with an auto-approved $4,000 Indemnity transaction and its queued posting request.</summary>
    private async Task<(Guid ClaimId, Guid TransactionId, GlPostingJobRequest Request)> AutoApprovedPostingAsync(HttpClient? client = null)
    {
        using var ownClient = client is null ? await SignInAsync("handler") : null;
        var user = client ?? ownClient!;
        var claimId = await CreateClaimWithPolicyAsync(user);
        var (transactionId, _) = await SubmitAsync(user, claimId, 4_000m, Guid.NewGuid());
        return (claimId, transactionId, _factory.QueuedGlPostings().Single(r => r.ReserveTransactionId == transactionId));
    }

    /// <summary>
    /// Fails a queued posting job the way a worker does after an exception, as if it had already been retried
    /// <paramref name="retriesSoFar"/> times, and returns the state Hangfire leaves it in.
    /// </summary>
    private string FailPostingJob(GlPostingJobRequest request, int retriesSoFar)
    {
        var client = _factory.Services.GetRequiredService<IBackgroundJobClient>();
        string jobId = client.Enqueue<PostGlReserveChangeJob>(job => job.ExecuteAsync(request, null, CancellationToken.None));
        using var connection = _factory.Services.GetRequiredService<JobStorage>().GetConnection();
        connection.SetJobParameter(jobId, RetryCountParameter, retriesSoFar.ToString(CultureInfo.InvariantCulture));

        client.ChangeState(jobId, new FailedState(new InvalidOperationException("GL unavailable")), EnqueuedState.StateName);

        return connection.GetJobData(jobId).State;
    }

    private async Task RunFailureJobAsync(GlPostingJobRequest request, string reason)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<GlPostingFailureJob>().ExecuteAsync(request, "failed-job", reason, default);
    }

    /// <summary>Sends a command the way a job does: with the job's tenant set in the scope.</summary>
    private async Task RunInJobScopeAsync<T>(GlPostingJobRequest request, Func<ISender, Task<T>> send)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundJobScope>().Enter(request.OrganizationEntityId);
        await send(scope.ServiceProvider.GetRequiredService<ISender>());
    }
}
