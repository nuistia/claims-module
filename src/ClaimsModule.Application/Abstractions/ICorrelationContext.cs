namespace ClaimsModule.Application.Abstractions;

/// <summary>
/// The correlation id of the current HTTP request (spec 14.2: propagated to every audit entry of that request).
/// Set by the API's correlation-id middleware; null outside a request, for example in a background job.
/// </summary>
public interface ICorrelationContext
{
    Guid? CorrelationId { get; }
}
