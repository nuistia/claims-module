using ClaimsModule.Application.Claims.AcknowledgeValidationIssue;
using ClaimsModule.Application.Claims.AddParty;
using ClaimsModule.Application.Claims.ChangeStatus;
using ClaimsModule.Application.Claims.CheckIntake;
using ClaimsModule.Application.Claims.CreateClaim;
using ClaimsModule.Application.Claims.GetClaimAuditLog;
using ClaimsModule.Application.Claims.GetClaimDetail;
using ClaimsModule.Application.Claims.LinkPolicy;
using ClaimsModule.Application.Claims.ListClaims;
using ClaimsModule.Application.Claims.RemoveParty;
using ClaimsModule.Application.Claims.UpdateNotes;
using ClaimsModule.Application.Claims.ValidateClaim;
using ClaimsModule.Application.Claims.WaiveValidationIssue;
using ClaimsModule.Application.Common;
using ClaimsModule.Domain.Claims.Enums;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

/// <summary>Claims: FNOL intake, the dashboard list, the claim detail and changes after intake (spec 10.1).</summary>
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

    /// <summary>
    /// Dry run of the intake checks on FNOL form data: returns the validation issues the claim would get (no claimant,
    /// no policy, loss date outside the policy period, no risk objects) and saves nothing. Not in spec 10.1; the form
    /// uses it to show the warnings before Create Claim (decisions.md F2).
    /// </summary>
    [HttpPost("intake-check")]
    [ProducesResponseType<IReadOnlyList<IntakeIssueDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CheckIntake(CheckClaimIntakeQuery query, CancellationToken cancellationToken) =>
        OkOrProblem(await Sender.Send(query, cancellationToken));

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

    /// <summary>One page of the claim's audit log, newest first. The log is append-only: there is no edit or delete.</summary>
    [HttpGet("{id:guid}/audit")]
    [ProducesResponseType<PagedResult<AuditEntryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> GetAuditLog(
        Guid id, int page = 1, int pageSize = PagingLimits.DefaultPageSize, CancellationToken cancellationToken = default) =>
        OkOrProblem(await Sender.Send(new GetClaimAuditLogQuery(id, page, pageSize), cancellationToken));

    /// <summary>Runs the intake checks again and returns all of the claim's validation issues.</summary>
    [HttpPost("{id:guid}/validate")]
    [ProducesResponseType<IReadOnlyList<ValidationIssueDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Validate(Guid id, CancellationToken cancellationToken) =>
        OkOrProblem(await Sender.Send(new ValidateClaimCommand(id), cancellationToken));

    /// <summary>Adds a party. Adding a Claimant resolves the "no claimant" issue.</summary>
    [HttpPost("{id:guid}/parties")]
    [ProducesResponseType<AddedPartyDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AddParty(Guid id, NewClaimParty party, CancellationToken cancellationToken)
    {
        var added = await Sender.Send(new AddClaimPartyCommand(id, party), cancellationToken);
        return added.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id }, new AddedPartyDto(added.Value))
            : ProblemFor(added);
    }

    /// <summary>Soft-removes a party. Removing the last active Claimant returns 422.</summary>
    [HttpDelete("{id:guid}/parties/{partyId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RemoveParty(Guid id, Guid partyId, CancellationToken cancellationToken) =>
        NoContentOrProblem(await Sender.Send(new RemoveClaimPartyCommand(id, partyId), cancellationToken));

    /// <summary>Links a policy to a claim logged without one, and checks the loss date against its period.</summary>
    [HttpPut("{id:guid}/policy")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> LinkPolicy(Guid id, LinkPolicyRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return NoContentOrProblem(await Sender.Send(new LinkPolicyCommand(id, request.PolicyId ?? Guid.Empty), cancellationToken));
    }

    /// <summary>Replaces the claim notes; blank text clears them.</summary>
    [HttpPut("{id:guid}/notes")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> UpdateNotes(Guid id, UpdateNotesRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return NoContentOrProblem(await Sender.Send(new UpdateClaimNotesCommand(id, request.Notes), cancellationToken));
    }

    /// <summary>Acknowledges an open Warning.</summary>
    [HttpPost("{id:guid}/validation-issues/{issueId:guid}/acknowledge")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AcknowledgeValidationIssue(Guid id, Guid issueId, CancellationToken cancellationToken) =>
        NoContentOrProblem(await Sender.Send(new AcknowledgeValidationIssueCommand(id, issueId), cancellationToken));

    /// <summary>Waives an open Critical issue; a reason is required.</summary>
    [HttpPost("{id:guid}/validation-issues/{issueId:guid}/waive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> WaiveValidationIssue(
        Guid id, Guid issueId, WaiveValidationIssueRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return NoContentOrProblem(await Sender.Send(new WaiveValidationIssueCommand(id, issueId, request.Reason), cancellationToken));
    }

    /// <summary>
    /// Moves the claim to another status along the state machine. A move that isn't allowed gives 422 with the valid
    /// next statuses; failed conditions give 422 listing all of them. Reopened reopens a Closed claim straight to Open
    /// and needs a Supervisor or Manager. Closing a claim whose reserves still hold a balance needs
    /// <c>confirmOpenReserves: true</c> and a reason.
    /// </summary>
    [HttpPut("{id:guid}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ChangeStatus(Guid id, ChangeStatusRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return NoContentOrProblem(await Sender.Send(
            new ChangeClaimStatusCommand(id, request.TargetStatus, request.Reason, request.ConfirmOpenReserves), cancellationToken));
    }
}

/// <summary>Response of <c>POST /api/claims/{id}/parties</c>.</summary>
public sealed record AddedPartyDto(Guid PartyId);

/// <summary>Body of <c>PUT /api/claims/{id}/policy</c>. Nullable so a missing value reaches the validator (422).</summary>
public sealed record LinkPolicyRequest(Guid? PolicyId);

/// <summary>
/// Body of <c>PUT /api/claims/{id}/status</c> (spec 10.1: <c>{ targetStatus, reason? }</c>, plus the CC-04 confirmation).
/// The status is nullable so a missing value reaches the validator (422).
/// </summary>
public sealed record ChangeStatusRequest(ClaimStatus? TargetStatus, string? Reason, bool ConfirmOpenReserves = false);

/// <summary>Body of <c>PUT /api/claims/{id}/notes</c>.</summary>
public sealed record UpdateNotesRequest(string? Notes);

/// <summary>Body of <c>POST .../validation-issues/{issueId}/waive</c>. Nullable so a missing reason gets a 422.</summary>
public sealed record WaiveValidationIssueRequest(string? Reason);
