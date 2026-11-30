using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Documents.GetDocumentDownloadUrl;

/// <summary>
/// A fresh 1-hour link for one document: the Download button asks for it, so a list loaded more than an hour ago
/// still downloads (spec 11.3; BR-D-02).
/// </summary>
public sealed record GetDocumentDownloadUrlQuery(Guid ClaimId, Guid DocumentId) : IQuery<DocumentDownloadLinkDto>;
