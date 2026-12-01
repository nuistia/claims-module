using System.Diagnostics;
using ClaimsModule.Domain.Common.Enums;
using ClaimsModule.Domain.Common.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace ClaimsModule.API.Errors;

/// <summary>
/// Builds every error body in the shape of spec 10.4:
/// <c>{ "type": "ValidationError", "title": "...", "status": 422, "errors": { "LossDate": ["..."] }, "traceId": "..." }</c>.
/// </summary>
internal static class ApiProblems
{
    /// <summary>A failed <see cref="Result"/>. The first error's type decides the status (ARCHITECTURE.md, section 4.9).</summary>
    public static ProblemDetails FromResult(Result result, HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(result);

        var (status, type, title) = result.Error.Type switch
        {
            ErrorType.Validation or ErrorType.BusinessRule =>
                (StatusCodes.Status422UnprocessableEntity, "ValidationError", "One or more validation errors occurred."),
            ErrorType.NotFound => (StatusCodes.Status404NotFound, "NotFound", "The requested resource was not found."),
            ErrorType.Forbidden => (StatusCodes.Status403Forbidden, "Forbidden", "You are not allowed to do this."),
            ErrorType.Conflict => (StatusCodes.Status409Conflict, "Conflict", "The request conflicts with the current state."),
            _ => throw new UnreachableException($"Unknown error type {result.Error.Type}."),
        };

        // An error tied to an input field goes under that field, any other under its code (decisions.md A12).
        var errors = result.Errors
            .GroupBy(error => error.Field ?? error.Code)
            .ToDictionary(group => group.Key, group => group.Select(error => error.Description).ToArray());

        return Create(status, type, title, errors, httpContext);
    }

    /// <summary>A request MVC couldn't bind, for example malformed JSON (decisions.md A18).</summary>
    public static ProblemDetails FromModelState(ModelStateDictionary modelState, HttpContext httpContext)
    {
        var errors = modelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .ToDictionary(
                entry => string.IsNullOrEmpty(entry.Key) ? "Request" : entry.Key.TrimStart('$', '.'),
                entry => entry.Value!.Errors.Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? "The value is invalid." : e.ErrorMessage).ToArray());

        return Create(StatusCodes.Status400BadRequest, "BadRequest", "The request could not be read.", errors, httpContext);
    }

    public static ProblemDetails Create(
        int status, string type, string title, IDictionary<string, string[]> errors, HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var problem = new ProblemDetails { Type = type, Title = title, Status = status };
        problem.Extensions["errors"] = errors;
        problem.Extensions["traceId"] = TraceId(httpContext);
        return problem;
    }

    public static string TraceId(HttpContext httpContext) => Activity.Current?.Id ?? httpContext.TraceIdentifier;
}
