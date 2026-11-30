using ClaimsModule.Application.Abstractions;

namespace ClaimsModule.Infrastructure.Correlation;

/// <summary>
/// Holds the correlation id of the current unit of work: set once by the API's correlation-id middleware for a
/// request, or by a background job from its arguments (decisions.md A14, B23).
/// </summary>
public sealed class CorrelationContext : ICorrelationContext
{
    public Guid? CorrelationId { get; set; }
}
