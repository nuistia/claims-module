using ClaimsModule.Application.Claims.GetClaimDetail;
using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Claims.ValidateClaim;

/// <summary>
/// Runs the intake checks again on a saved claim (spec 5.4, "may also be called explicitly via the validate
/// endpoint") and returns all of its validation issues. A command, because it can raise and resolve issues.
/// </summary>
public sealed record ValidateClaimCommand(Guid ClaimId) : ICommand<IReadOnlyList<ValidationIssueDto>>;
