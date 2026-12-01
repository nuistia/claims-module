using ClaimsModule.Infrastructure.Correlation;
namespace ClaimsModule.API.Correlation;

/// <summary>
/// Gives every request a correlation id (spec 14.2; ARCHITECTURE.md, section 4.9): the caller's
/// <c>X-Correlation-ID</c> header when it is a GUID, otherwise a new one. The id is returned in the same header,
/// added to the logging scope and offered to the audit log through <see cref="CorrelationContext"/>.
/// </summary>
internal sealed class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-ID";

    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, CorrelationContext correlationContext)
    {
        // The audit column is a GUID, so any other value is replaced rather than stored.
        var correlationId = Guid.TryParse(context.Request.Headers[HeaderName], out var fromHeader)
            ? fromHeader
            : Guid.NewGuid();

        correlationContext.CorrelationId = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId.ToString();
            return Task.CompletedTask;
        });

        using (_logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await _next(context);
        }
    }
}
