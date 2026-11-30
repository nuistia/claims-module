using ClaimsModule.API.Auth;
using ClaimsModule.Application.Reserves;
using ClaimsModule.Application.Reserves.AdjustReserve;
using ClaimsModule.Application.Reserves.ApproveReserve;
using ClaimsModule.Application.Reserves.GetClaimReserves;
using ClaimsModule.Application.Reserves.RejectReserve;
using ClaimsModule.Application.Reserves.RetractReserve;
using ClaimsModule.Application.Reserves.RetryPosting;
using ClaimsModule.Application.Reserves.SetReserveLimitOverride;
using ClaimsModule.Application.Reserves.SubmitReserve;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Reserves.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

/// <summary>
/// Reserves of a claim (spec 10.2): submit, adjust, approve, reject and retract transactions, retry a failed GL posting,
/// read the summary and history, and set the Manager's $10M override. Reserves are event-sourced: every change is a
/// new transaction.
/// </summary>
[Route("api/claims/{claimId:guid}")]
public sealed class ReservesController : ApiControllerBase
{
    public ReservesController(ISender sender)
        : base(sender)
    {
    }

    /// <summary>The balance and pending amount per component, and the full transaction history (newest first).</summary>
    [HttpGet("reserves")]
    [ProducesResponseType<ClaimReservesDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> List(Guid claimId, CancellationToken cancellationToken) =>
        OkOrProblem(await Sender.Send(new GetClaimReservesQuery(claimId), cancellationToken));

    /// <summary>
    /// Opens or changes a reserve component with an Add, Adjust or Reverse transaction (Add when left out). Within
    /// the auto-approval limit it is approved at once; above it, it waits for a Supervisor or Manager. A Reverse takes
    /// no amount. Returns the transaction and any warning, such as the $10M claim limit.
    /// </summary>
    [HttpPost("reserves")]
    [ProducesResponseType<ReserveSubmissionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Submit(Guid claimId, SubmitReserveRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var submitted = await Sender.Send(
            new SubmitReserveCommand(claimId, request.Component, request.Amount, request.ChangeReason, request.TransactionType),
            cancellationToken);
        return CreatedOrProblem(claimId, submitted);
    }

    /// <summary>
    /// Adjusts a reserve component by adding an Adjust transaction; the reserve is never updated in place. A negative
    /// amount lowers it, as long as the balance stays at or above zero (except SubrogationRecoverable).
    /// </summary>
    [HttpPut("reserves/{reserveId:guid}")]
    [ProducesResponseType<ReserveSubmissionDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Adjust(Guid claimId, Guid reserveId, AdjustReserveRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var adjusted = await Sender.Send(
            new AdjustReserveCommand(claimId, reserveId, request.Amount, request.ChangeReason), cancellationToken);
        return CreatedOrProblem(claimId, adjusted);
    }

    /// <summary>
    /// Approves a pending transaction. Supervisors approve up to the supervisor limit, Managers above it; nobody
    /// approves their own.
    /// </summary>
    [HttpPost("reserves/{txnId:guid}/approve")]
    [Authorize(Policy = AuthorizationPolicies.CanApproveReserves)]
    [ProducesResponseType<ReserveTransactionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Approve(Guid claimId, Guid txnId, CancellationToken cancellationToken) =>
        OkOrProblem(await Sender.Send(new ApproveReserveCommand(claimId, txnId), cancellationToken));

    /// <summary>Rejects a pending transaction with a reason. Same authority as approving; the submitter retracts instead.</summary>
    [HttpPost("reserves/{txnId:guid}/reject")]
    [Authorize(Policy = AuthorizationPolicies.CanApproveReserves)]
    [ProducesResponseType<ReserveTransactionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Reject(Guid claimId, Guid txnId, RejectReserveRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return OkOrProblem(await Sender.Send(new RejectReserveCommand(claimId, txnId, request.RejectionReason), cancellationToken));
    }

    /// <summary>The submitter withdraws their own pending transaction; it becomes Cancelled.</summary>
    [HttpPost("reserves/{txnId:guid}/retract")]
    [ProducesResponseType<ReserveTransactionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Retract(Guid claimId, Guid txnId, CancellationToken cancellationToken) =>
        OkOrProblem(await Sender.Send(new RetractReserveCommand(claimId, txnId), cancellationToken));

    /// <summary>
    /// Queues a failed GL posting again, with the same idempotency key (the retry button on a Failed posting). Only a
    /// transaction whose posting status is Failed can be retried; any other returns 422.
    /// </summary>
    [HttpPost("reserves/{txnId:guid}/retry-posting")]
    [ProducesResponseType<ReserveTransactionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RetryPosting(Guid claimId, Guid txnId, CancellationToken cancellationToken) =>
        OkOrProblem(await Sender.Send(new RetryGlPostingCommand(claimId, txnId), cancellationToken));

    /// <summary>A Manager lets the claim's reserves total more than $10M. Setting it again changes nothing.</summary>
    [HttpPut("reserve-limit-override")]
    [Authorize(Policy = AuthorizationPolicies.CanSetReserveLimitOverride)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> SetReserveLimitOverride(Guid claimId, CancellationToken cancellationToken) =>
        NoContentOrProblem(await Sender.Send(new SetReserveLimitOverrideCommand(claimId), cancellationToken));

    /// <summary>201 pointing at the claim's reserves, or the spec 10.4 error body.</summary>
    private IActionResult CreatedOrProblem(Guid claimId, Result<ReserveSubmissionDto> result) =>
        result.IsSuccess
            ? CreatedAtAction(nameof(List), new { claimId }, result.Value)
            : ProblemFor(result);
}

/// <summary>
/// Body of <c>POST /api/claims/{id}/reserves</c> (spec 10.2). Values are nullable so a missing one reaches the
/// validator (422).
/// </summary>
public sealed record SubmitReserveRequest(
    ReserveComponentType? Component, decimal? Amount, string? ChangeReason, ReserveTransactionType? TransactionType);

/// <summary>Body of <c>PUT /api/claims/{id}/reserves/{reserveId}</c>.</summary>
public sealed record AdjustReserveRequest(decimal? Amount, string? ChangeReason);

/// <summary>Body of <c>POST .../reserves/{txnId}/reject</c> (spec 10.2: <c>{ rejectionReason }</c>).</summary>
public sealed record RejectReserveRequest(string? RejectionReason);
