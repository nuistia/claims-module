using System.Text;
using ClaimsModule.API.Errors;
using ClaimsModule.Application.Abstractions.Idempotency;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ClaimsModule.API.Idempotency;

/// <summary>
/// Makes write requests sent with an <c>Idempotency-Key</c> header safe to repeat (spec 10; ARCHITECTURE.md,
/// section 4.10; decisions.md B26). Without the header nothing changes.
/// </summary>
/// <remarks>
/// <para>Three phases, each its own short transaction in <see cref="IIdempotencyStore"/>:</para>
/// <list type="number">
/// <item>Claim the key (an INSERT the unique index lets only one request win). A repeat gets the stored response
/// (with <c>Idempotent-Replayed: true</c>), 409 while the first is still running, or 422 if the key was used for a
/// different request.</item>
/// <item>Run the action as usual: MediatR, the Unit of Work and its own transaction.</item>
/// <item>Store a 2xx response, or release the key after any failure so the client can fix the request and retry.</item>
/// </list>
/// <para>
/// It is a resource filter, so it runs after authorization (the key belongs to the signed-in user) and before model
/// binding (it can read the body first, and a repeat never reaches the action).
/// </para>
/// </remarks>
internal sealed class IdempotencyFilter : IAsyncResourceFilter
{
    private static readonly HashSet<string> WriteMethods =
        new([HttpMethods.Post, HttpMethods.Put, HttpMethods.Patch, HttpMethods.Delete], StringComparer.OrdinalIgnoreCase);

    private readonly IIdempotencyStore _store;

    public IdempotencyFilter(IIdempotencyStore store)
    {
        _store = store;
    }

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var httpContext = context.HttpContext;
        if (!WriteMethods.Contains(httpContext.Request.Method)
            || context.Filters.OfType<SkipIdempotencyAttribute>().Any()
            || !httpContext.Request.Headers.TryGetValue(IdempotencyKey.HeaderName, out var headerValues))
        {
            await next();
            return;
        }

        if (!IdempotencyKey.TryRead(headerValues, out string key))
        {
            context.Result = Problem(
                httpContext,
                StatusCodes.Status422UnprocessableEntity,
                "ValidationError",
                "One or more validation errors occurred.",
                $"The key must be 1 to {IdempotencyKey.MaxLength} printable ASCII characters, for example a UUID.");
            return;
        }

        var cancellationToken = httpContext.RequestAborted;
        string requestHash = await RequestFingerprint.ComputeAsync(httpContext.Request, cancellationToken);
        var start = await _store.BeginAsync(key, requestHash, cancellationToken);

        switch (start.Outcome)
        {
            case IdempotencyOutcome.Replay:
                context.Result = Replay(httpContext, start.Response!);
                return;
            case IdempotencyOutcome.InProgress:
                context.Result = Problem(
                    httpContext,
                    StatusCodes.Status409Conflict,
                    "Conflict",
                    "The request conflicts with the current state.",
                    "A request with this key is still being processed. Try again shortly.");
                return;
            case IdempotencyOutcome.Mismatch:
                context.Result = Problem(
                    httpContext,
                    StatusCodes.Status422UnprocessableEntity,
                    "ValidationError",
                    "One or more validation errors occurred.",
                    "This key was already used for a different request. Send a new key for a new request.");
                return;
        }

        await RunAndRecordAsync(httpContext, start.RecordId!.Value, next);
    }

    private async Task RunAndRecordAsync(HttpContext httpContext, Guid recordId, ResourceExecutionDelegate next)
    {
        // The response is written to a buffer first, so it can be stored before the client sees it.
        Stream originalBody = httpContext.Response.Body;
        using var buffer = new MemoryStream();
        httpContext.Response.Body = buffer;

        ResourceExecutedContext executed;
        try
        {
            executed = await next();
        }
        catch
        {
            httpContext.Response.Body = originalBody;
            await _store.ReleaseAsync(recordId, CancellationToken.None);
            throw;
        }

        httpContext.Response.Body = originalBody;

        // An unhandled exception is rethrown by MVC after this filter, and the exception handler writes the 500.
        bool failed = executed.Exception is not null && !executed.ExceptionHandled;
        if (failed || !IsSuccess(httpContext.Response.StatusCode))
        {
            // CancellationToken.None: the key must be freed even when the client has gone away.
            await _store.ReleaseAsync(recordId, CancellationToken.None);
        }
        else
        {
            var response = new StoredResponse(
                httpContext.Response.StatusCode,
                httpContext.Response.ContentType,
                httpContext.Response.Headers.Location.ToString() is { Length: > 0 } location ? location : null,
                buffer.Length > 0 ? Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length) : null);

            // Stored before the client gets it: if storing fails, the client sees an error and the key stays
            // InProgress, so a retry gets 409 instead of running the command a second time (decisions.md B26).
            await _store.CompleteAsync(recordId, response, CancellationToken.None);
        }

        if (!failed)
        {
            buffer.Position = 0;
            await buffer.CopyToAsync(originalBody, httpContext.RequestAborted);
        }
    }

    private static bool IsSuccess(int statusCode) => statusCode is >= StatusCodes.Status200OK and < StatusCodes.Status300MultipleChoices;

    private static ContentResult Replay(HttpContext httpContext, StoredResponse response)
    {
        httpContext.Response.Headers[IdempotencyKey.ReplayedHeaderName] = "true";
        if (response.Location is not null)
        {
            httpContext.Response.Headers.Location = response.Location;
        }

        return new ContentResult
        {
            StatusCode = response.StatusCode,
            ContentType = response.ContentType,
            Content = response.Body,
        };
    }

    private static ObjectResult Problem(HttpContext httpContext, int status, string type, string title, string message)
    {
        var errors = new Dictionary<string, string[]> { [IdempotencyKey.HeaderName] = [message] };
        return new ObjectResult(ApiProblems.Create(status, type, title, errors, httpContext))
        {
            StatusCode = status,
            ContentTypes = { "application/problem+json" },
        };
    }
}
