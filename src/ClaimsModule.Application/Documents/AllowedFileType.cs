namespace ClaimsModule.Application.Documents;

/// <summary>
/// One entry of the upload allowlist (spec 13): the MIME type stored for the document, the file extensions that
/// belong to it, other MIME types browsers send for it, and the first bytes every such file starts with.
/// </summary>
/// <param name="ContentType">The MIME type stored and served for the document.</param>
/// <param name="Extensions">Lower-case extensions, with the dot.</param>
/// <param name="ContentTypeAliases">Other MIME types browsers send for the same files.</param>
/// <param name="Signature">The leading "magic" bytes; empty for plain-text types, which have none.</param>
public sealed record AllowedFileType(
    string ContentType,
    IReadOnlyList<string> Extensions,
    IReadOnlyList<string> ContentTypeAliases,
    IReadOnlyList<byte> Signature)
{
    /// <summary>Whether the declared MIME type is this type or one of its aliases (case and parameters ignored).</summary>
    public bool Accepts(string declaredContentType) =>
        string.Equals(declaredContentType, ContentType, StringComparison.OrdinalIgnoreCase)
        || ContentTypeAliases.Contains(declaredContentType, StringComparer.OrdinalIgnoreCase);
}
