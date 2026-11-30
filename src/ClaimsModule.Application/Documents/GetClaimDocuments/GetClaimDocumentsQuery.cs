using ClaimsModule.Application.Messaging;

namespace ClaimsModule.Application.Documents.GetClaimDocuments;

/// <summary>The claim's documents, newest first, each with a 1-hour download link (spec 10; BR-D-02).</summary>
public sealed record GetClaimDocumentsQuery(Guid ClaimId) : IQuery<IReadOnlyList<DocumentDto>>;
