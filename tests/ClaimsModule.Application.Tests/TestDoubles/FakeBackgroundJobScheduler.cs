using ClaimsModule.Application.Abstractions.BackgroundJobs;

namespace ClaimsModule.Application.Tests.TestDoubles;

/// <summary>Records the jobs the code under test queues; can be told to fail like an unreachable job store.</summary>
internal sealed class FakeBackgroundJobScheduler : IBackgroundJobScheduler
{
    public List<GlPostingJobRequest> GlPostings { get; } = [];

    public bool Fail { get; set; }

    public string EnqueueGlPosting(GlPostingJobRequest request)
    {
        if (Fail)
        {
            throw new InvalidOperationException("Job storage unavailable.");
        }

        GlPostings.Add(request);
        return GlPostings.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}

/// <summary>A fixed correlation id.</summary>
internal sealed class FakeCorrelationContext(Guid? correlationId) : Abstractions.ICorrelationContext
{
    public Guid? CorrelationId => correlationId;
}
