using ClaimsModule.Application.Abstractions;

namespace ClaimsModule.API.Correlation;

/// <summary>Holds the current request's correlation id; set once by <see cref="CorrelationIdMiddleware"/>.</summary>
internal sealed class CorrelationContext : ICorrelationContext
{
    public Guid? CorrelationId { get; set; }
}
