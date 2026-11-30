using System.Text;

namespace ClaimsModule.Application.Documents;

/// <summary>
/// File names of uploads: the name shown to users, and the safe name used in the storage path (BR-D-01: sanitised
/// against path traversal; ARCHITECTURE.md, section 4.7).
/// </summary>
public static class DocumentFileNames
{
    /// <summary>
    /// The longest safe name in a storage path. With the two ids and the document id (3 × 36 characters plus
    /// separators) the path stays well inside <c>ClaimDocument.BlobPathMaxLength</c>.
    /// </summary>
    public const int SafeNameMaxLength = 100;

    /// <summary>Used when nothing of the name is left after sanitising.</summary>
    public const string FallbackName = "file";

    private const char Replacement = '_';

    /// <summary>
    /// The file name without any folder part a browser may send (both <c>/</c> and <c>\</c> count, whatever the
    /// server's OS), trimmed. This is what users see.
    /// </summary>
    public static string DisplayName(string uploadedFileName)
    {
        ArgumentNullException.ThrowIfNull(uploadedFileName);
        int lastSeparator = uploadedFileName.LastIndexOfAny(['/', '\\']);
        return uploadedFileName[(lastSeparator + 1)..].Trim();
    }

    /// <summary>
    /// A name made only of ASCII letters, digits, '.', '-' and '_' (anything else becomes '_'), with no leading dots,
    /// at most <see cref="SafeNameMaxLength"/> characters long and keeping its extension. It can't climb out of its
    /// folder or hide as a dot file.
    /// </summary>
    public static string SafeName(string uploadedFileName)
    {
        string displayName = DisplayName(uploadedFileName);

        var builder = new StringBuilder(displayName.Length);
        foreach (char c in displayName)
        {
            builder.Append(char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : Replacement);
        }

        string safe = builder.ToString().TrimStart('.');
        if (safe.Length == 0 || safe.All(c => c is '.' or Replacement))
        {
            safe = FallbackName + Path.GetExtension(safe);
        }

        if (safe.Length > SafeNameMaxLength)
        {
            string extension = Path.GetExtension(safe);
            if (extension.Length >= SafeNameMaxLength)
            {
                extension = string.Empty;
            }

            safe = safe[..(SafeNameMaxLength - extension.Length)] + extension;
        }

        return safe;
    }

    /// <summary>
    /// The path inside the <c>claim-documents</c> container: <c>{organisationId}/{claimId}/{documentId}-{safeName}</c>.
    /// Spec 13 gives <c>{organisationId}/{claimId}/{sanitisedFilename}</c>; the document id prefix keeps two files
    /// with the same name from overwriting each other (decisions.md B25).
    /// </summary>
    public static string StoragePath(Guid organizationEntityId, Guid claimId, Guid documentId, string uploadedFileName) =>
        $"{organizationEntityId}/{claimId}/{documentId}-{SafeName(uploadedFileName)}";
}
