using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Documents.Enums;

namespace ClaimsModule.Application.Documents.UploadClaimDocument;

/// <summary>
/// Attaches a file to a claim (spec 10: <c>POST /api/claims/{id}/documents</c>, multipart). Values are nullable so a
/// missing one reaches the validator (422).
/// </summary>
public sealed record UploadClaimDocumentCommand(
    Guid ClaimId, DocumentType? DocumentType, string? Notes, UploadedFile? File) : ICommand<DocumentDto>;
