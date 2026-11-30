using ClaimsModule.Application.ReferenceData.GetCauseOfLossCodes;
using ClaimsModule.Application.ReferenceData.GetClaimStatuses;
using ClaimsModule.Domain.ReferenceData.Enums;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

/// <summary>Lookup lists for the forms and filters (spec 10.3).</summary>
[Route("api/reference")]
public sealed class ReferenceDataController : ApiControllerBase
{
    public ReferenceDataController(ISender sender)
        : base(sender)
    {
    }

    /// <summary>Active cause of loss codes, optionally of one peril category.</summary>
    [HttpGet("cause-of-loss-codes")]
    [ProducesResponseType<IReadOnlyList<CauseOfLossCodeDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCauseOfLossCodes(PerilCategory? perilCategory, CancellationToken cancellationToken) =>
        OkOrProblem(await Sender.Send(new GetCauseOfLossCodesQuery(perilCategory), cancellationToken));

    /// <summary>Every claim status with its valid next statuses and the role each move needs.</summary>
    [HttpGet("claim-statuses")]
    [ProducesResponseType<IReadOnlyList<ClaimStatusDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetClaimStatuses(CancellationToken cancellationToken) =>
        OkOrProblem(await Sender.Send(new GetClaimStatusesQuery(), cancellationToken));
}
