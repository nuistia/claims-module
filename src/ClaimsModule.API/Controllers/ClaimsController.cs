using ClaimsModule.Application.Claims.CreateClaim;
using ClaimsModule.Application.Claims.GetClaimDetail;
using ClaimsModule.Application.Claims.ListClaims;
using ClaimsModule.Application.Common;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

/// <summary>Claims: FNOL intake, the dashboard list and the claim detail (spec 10.1).</summary>
[Route("api/claims")]
public sealed class ClaimsController : ApiControllerBase
{
    public ClaimsController(ISender sender)
        : base(sender)
    {
    }

    /// <summary>
    /// Creates a Draft claim (FNOL) with its loss event, parties and risk objects in one transaction, and returns
    /// it with its new claim number. Broken field rules give 422 and save nothing; missing claimant, policy or
    /// risk objects are saved as validation issues on the claim.
    /// </summary>
    [HttpPost]
    [ProducesResponseType<ClaimDetailDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Create(CreateClaimCommand command, CancellationToken cancellationToken)
    {
        var created = await Sender.Send(command, cancellationToken);
        if (created.IsFailure)
        {
            return ProblemFor(created);
        }

        // The command returns only the id; the response body is the same detail that GET returns.
        var detail = await Sender.Send(new GetClaimDetailQuery(created.Value.Id), cancellationToken);
        return detail.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = detail.Value.Id }, detail.Value)
            : ProblemFor(detail);
    }

    /// <summary>One page of claims, newest first, filtered by any of the query parameters.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<ClaimSummaryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> List([FromQuery] ListClaimsQuery query, CancellationToken cancellationToken) =>
        OkOrProblem(await Sender.Send(query, cancellationToken));

    /// <summary>Full claim detail: parties, risk objects, validation issues, reserves, documents, recent audit entries.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ClaimDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken) =>
        OkOrProblem(await Sender.Send(new GetClaimDetailQuery(id), cancellationToken));
}
