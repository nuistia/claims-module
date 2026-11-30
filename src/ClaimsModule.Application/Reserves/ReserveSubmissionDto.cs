namespace ClaimsModule.Application.Reserves;

/// <summary>
/// Response of a reserve submission (spec 10.2): the new transaction with its approval status, and any warning to show,
/// for example the $10M claim limit (BR-R-05; decisions.md B18).
/// </summary>
public sealed record ReserveSubmissionDto(ReserveTransactionDto Transaction, IReadOnlyList<string> Warnings);
