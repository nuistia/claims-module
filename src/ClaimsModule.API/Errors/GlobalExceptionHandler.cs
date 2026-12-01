using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.API.Errors;

/// <summary>
/// Turns unexpected exceptions into the spec 10.4 body (ARCHITECTURE.md, section 4.9). Expected failures never get
/// here: they are <c>Result</c> values. A concurrency conflict (stale <c>RowVer</c>) becomes 409; anything else
/// becomes 500 without details, and is logged with its stack trace.
/// </summary>
internal sealed partial class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var problem = exception is DbUpdateConcurrencyException
            ? ApiProblems.Create(
                StatusCodes.Status409Conflict,
                "Conflict",
                "The record was changed by someone else.",
                new Dictionary<string, string[]> { ["Concurrency"] = ["The record was changed by someone else. Reload it and try again."] },
                httpContext)
            : ApiProblems.Create(
                StatusCodes.Status500InternalServerError,
                "ServerError",
                "An unexpected error occurred.",
                new Dictionary<string, string[]>(),
                httpContext);

        if (problem.Status == StatusCodes.Status500InternalServerError)
        {
            LogUnhandled(exception);
        }
        else
        {
            LogConcurrencyConflict(exception.Message);
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        await httpContext.Response.WriteAsJsonAsync(problem, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json", cancellationToken);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception")]
    private partial void LogUnhandled(Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Concurrency conflict: {Detail}")]
    private partial void LogConcurrencyConflict(string detail);
}
