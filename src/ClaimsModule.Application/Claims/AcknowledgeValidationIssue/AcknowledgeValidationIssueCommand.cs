using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Claims.AcknowledgeValidationIssue;

/// <summary>Clears an open Warning (BR-C-02). Handler and above (decisions.md D8): every signed-in user.</summary>
public sealed record AcknowledgeValidationIssueCommand(Guid ClaimId, Guid IssueId) : ICommand;
