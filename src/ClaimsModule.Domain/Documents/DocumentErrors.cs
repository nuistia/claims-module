using ClaimsModule.Domain.Common.Results;

namespace ClaimsModule.Domain.Documents;

/// <summary>Expected failures for claim documents. The codes are stable; clients and tests may rely on them.</summary>
public static class DocumentErrors
{
    public static Error NotFound(Guid documentId) =>
        Error.NotFound("Document.NotFound", $"Document '{documentId}' was not found on this claim.");
}
