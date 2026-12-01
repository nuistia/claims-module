using ClaimsModule.Application.Abstractions.Audit;
using ClaimsModule.Domain.Audit;
using ClaimsModule.Domain.Documents;
using ClaimsModule.Domain.Documents.Events;
using MediatR;

namespace ClaimsModule.Application.Audit.EventHandlers;

/// <summary>Writes DOCUMENT_UPLOADED with RelatedEntityId = the document (spec 13, 14.1; BR-A-02).</summary>
internal sealed class DocumentUploadedAuditHandler : INotificationHandler<DocumentUploaded>
{
    private readonly IAuditLogService _auditLog;

    public DocumentUploadedAuditHandler(IAuditLogService auditLog)
    {
        _auditLog = auditLog;
    }

    public Task Handle(DocumentUploaded notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        _auditLog.Add(new AuditEntry(
            notification.ClaimId,
            AuditEventTypes.DocumentUploaded,
            $"Document {notification.DocumentName} uploaded.",
            notification.OccurredAt)
        {
            RelatedEntityId = notification.DocumentId,
            RelatedEntityType = nameof(ClaimDocument),
            NewValue = AuditJson.Serialize(new { notification.DocumentName }),
        });

        return Task.CompletedTask;
    }
}
