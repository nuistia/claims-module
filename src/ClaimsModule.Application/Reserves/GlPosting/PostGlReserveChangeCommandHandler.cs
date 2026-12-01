using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Audit;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Reserves;

namespace ClaimsModule.Application.Reserves.GlPosting;

/// <summary>
/// The posting is one conditional update, <c>SET PostingStatus = Posted WHERE Id = @id AND PostingStatus = Pending</c>,
/// and the <c>GL_POSTING_SIMULATED</c> entry is written in the same transaction only when that update changed a row.
/// Two runs racing for the same key can't both post: the second one updates nothing and writes nothing
/// (BR-R-06; decisions.md A6). Checking the status first and writing afterwards would leave a gap between the two.
/// </summary>
internal sealed class PostGlReserveChangeCommandHandler : ICommandHandler<PostGlReserveChangeCommand, bool>
{
    private readonly IReadDbContext _readDb;
    private readonly IReserveComponentRepository _reserveComponents;
    private readonly IAuditLogService _auditLog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public PostGlReserveChangeCommandHandler(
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

    public async Task<Result<bool>> Handle(PostGlReserveChangeCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var transaction = await GlPostingTransaction.FindAsync(
            _readDb, request.ClaimId, request.ReserveTransactionId, request.IdempotencyKey, cancellationToken);
        if (transaction is null)
        {
            return ReserveErrors.TransactionNotFound;
        }

        var journal = GlJournal.For(transaction.ComponentType, transaction.Amount, transaction.Currency);
        bool posted = false;

        await _unitOfWork.ExecuteInTransactionAsync(
            async ct =>
            {
                var now = _timeProvider.GetUtcNow();
                posted = await _reserveComponents.TryMarkPostedAsync(
                    request.ReserveTransactionId, request.IdempotencyKey, request.JobId, now, ct);
                if (!posted)
                {
                    return;
                }

                _auditLog.Add(new AuditEntry(request.ClaimId, AuditEventTypes.GlPostingSimulated, journal.Describe(), now)
                {
                    RelatedEntityId = request.ReserveTransactionId,
                    RelatedEntityType = nameof(ReserveTransaction),
                    NewValue = AuditJson.Serialize(new { request.IdempotencyKey, request.JobId, Journal = journal }),
                });
            },
            cancellationToken);

        return posted;
    }
}
