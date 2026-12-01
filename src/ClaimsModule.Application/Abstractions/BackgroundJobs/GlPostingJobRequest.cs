namespace ClaimsModule.Application.Abstractions.BackgroundJobs;

/// <summary>
/// The arguments of one GL posting job. The first three are the spec's job input (spec 12.1); the tenant and the
/// correlation id are ours, because a job has no signed-in user to take them from (decisions.md B23).
/// </summary>
/// <param name="ReserveTransactionId">The <c>ReserveHistory</c> row to post.</param>
/// <param name="ClaimId">The claim the transaction belongs to.</param>
/// <param name="IdempotencyKey"><c>Reserve:{ReserveId}:Change:{ChangeSequence}</c> (BR-R-06).</param>
/// <param name="OrganizationEntityId">The tenant the job reads and writes in.</param>
/// <param name="CorrelationId">The request that approved the transaction, or null when the recovery job queued it.</param>
public sealed record GlPostingJobRequest(
    Guid ReserveTransactionId,
    Guid ClaimId,
    string IdempotencyKey,
    Guid OrganizationEntityId,
    Guid? CorrelationId);
