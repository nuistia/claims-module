using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Claims.WaiveValidationIssue;

/// <summary>
/// Overrides an open Critical issue with a reason (spec 4.2, "or all waived"). Handler and above
/// (decisions.md D8): every signed-in user.
/// </summary>
public sealed record WaiveValidationIssueCommand(Guid ClaimId, Guid IssueId, string? Reason) : ICommand;
