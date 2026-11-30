using ClaimsModule.Application.Policies;
using ClaimsModule.Application.Policies.GetPolicyCoverage;
using ClaimsModule.Application.Policies.SearchPolicies;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

/// <summary>Simulated policies for FNOL step 1 (spec 6, 10.3).</summary>
[Route("api/policies")]
public sealed class PoliciesController : ApiControllerBase
{
    public PoliciesController(ISender sender)
        : base(sender)
    {
    }

    /// <summary>Policies whose number or client name contains <paramref name="q"/> (at most 20).</summary>
    [HttpGet("search")]
    [ProducesResponseType<IReadOnlyList<PolicyDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Search(string? q, CancellationToken cancellationToken) =>
        OkOrProblem(await Sender.Send(new SearchPoliciesQuery(q), cancellationToken));

    /// <summary>One policy's effective period and coverage types.</summary>
    [HttpGet("{id:guid}/coverage")]
    [ProducesResponseType<PolicyDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCoverage(Guid id, CancellationToken cancellationToken) =>
        OkOrProblem(await Sender.Send(new GetPolicyCoverageQuery(id), cancellationToken));
}
