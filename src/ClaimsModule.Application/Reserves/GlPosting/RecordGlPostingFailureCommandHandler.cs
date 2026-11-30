using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Audit;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.Reserves.GlPosting;

/// <summary>
/// Same pattern as the posting: a conditional update from Pending to Failed, and the audit entry only when it changed
/// a row, so a repeated run writes no second entry.
/// </summary>
internal sealed class RecordGlPostingFailureCommandHandler : ICommandHandler<RecordGlPostingFailureCommand, bool>
{
    /// <summary>Keeps a long exception message from filling the audit row.</summary>
    internal const int MaxReasonLength = 1000;

    private const string FailureDescription = "GL posting failed after all retries.";

    private readonly IReadDbContext _readDb;
    private readonly IReserveComponentRepository _reserveComponents;
    private readonly IAuditLogService _auditLog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public RecordGlPostingFailureCommandHandler(
        IReadDbContext readDb,
        IReserveComponentRepository reserveComponents,
        IAuditLogService auditLog,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _readDb = readDb;
        _reserveComponents = reserveComponents;
        _auditLog = auditLog;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<bool>> Handle(RecordGlPostingFailureCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var transaction = await GlPostingTransaction.FindAsync(
            _readDb, request.ClaimId, request.ReserveTransactionId, request.IdempotencyKey, cancellationToken);
        if (transaction is null)
        {
            return ReserveErrors.TransactionNotFound;
        }

        string reason = request.Reason.Length > MaxReasonLength ? request.Reason[..MaxReasonLength] : request.Reason;
        bool recorded = false;

        await _unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                var now = _timeProvider.GetUtcNow();
                recorded = await _reserveComponents.TryMarkPostingFailedAsync(
                    request.ReserveTransactionId, request.IdempotencyKey, request.JobId, now, ct);
                if (!recorded)
                {
                    return;
                }

                _auditLog.Add(new AuditEntry(request.ClaimId, AuditEventTypes.GlPostingFailed, FailureDescription, now)
                {
                    RelatedEntityId = request.ReserveTransactionId,
                    RelatedEntityType = nameof(ReserveTransaction),
                    NewValue = AuditJson.Serialize(new { request.IdempotencyKey, request.JobId, Reason = reason }),
                });
            },
            cancellationToken);

        return recorded;
    }
}
