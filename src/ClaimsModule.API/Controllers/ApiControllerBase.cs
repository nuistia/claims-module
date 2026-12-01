using ClaimsModule.API.Errors;
using ClaimsModule.Domain.Common.Results;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

/// <summary>
/// Base for the thin controllers: they only send a request through MediatR and turn its <see cref="Result"/>
/// into a response (CLAUDE.md, Backend architecture).
/// </summary>
[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected ApiControllerBase(ISender sender)
    {
        Sender = sender;
    }

    protected ISender Sender { get; }

    /// <summary>200 with the value, or the spec 10.4 error body.</summary>
    protected IActionResult OkOrProblem<T>(Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.IsSuccess ? Ok(result.Value) : ProblemFor(result);
    }

    /// <summary>204 for a successful command with no result, or the spec 10.4 error body.</summary>
    protected IActionResult NoContentOrProblem(Result result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.IsSuccess ? NoContent() : ProblemFor(result);
    }

    /// <summary>The spec 10.4 error body for a failed result.</summary>
    protected ObjectResult ProblemFor(Result result)
    {
        var problem = ApiProblems.FromResult(result, HttpContext);
        return new ObjectResult(problem)
        {
            StatusCode = problem.Status,
            ContentTypes = { "application/problem+json" },
        };
    }
}
