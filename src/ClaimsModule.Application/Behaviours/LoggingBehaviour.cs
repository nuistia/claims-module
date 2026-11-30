using System.Diagnostics;
using ClaimsModule.Domain.Common.Results;
using MediatR;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Application.Behaviours;

/// <summary>
/// Logs every request's name, duration and outcome. It runs first in the pipeline, so the time includes
/// validation. The correlation id comes from the logging scope that the API opens for each HTTP request.
/// </summary>
internal sealed partial class LoggingBehaviour<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    private readonly ILogger<LoggingBehaviour<TRequest, TResponse>> _logger;

    public LoggingBehaviour(ILogger<LoggingBehaviour<TRequest, TResponse>> logger)
    {
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        string requestName = typeof(TRequest).Name;
        long started = Stopwatch.GetTimestamp();

        LogHandling(requestName);
        var response = await next();
        double elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;

        if (response.IsSuccess)
        {
            LogSucceeded(requestName, elapsedMs);
        }
        else
        {
            LogFailed(requestName, elapsedMs, string.Join(", ", response.Errors.Select(e => e.Code)));
        }

        return response;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Handling {RequestName}")]
    private partial void LogHandling(string requestName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Handled {RequestName} in {ElapsedMs:0} ms")]
    private partial void LogSucceeded(string requestName, double elapsedMs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{RequestName} failed in {ElapsedMs:0} ms with {ErrorCodes}")]
    private partial void LogFailed(string requestName, double elapsedMs, string errorCodes);
}
