namespace ClaimsModule.Application.Documents;

/// <summary>Stable codes of the upload rules (spec 13), so tests and the frontend can rely on them.</summary>
internal static class DocumentErrorCodes
{
    public const string TypeRequired = "Document.Type.Required";
    public const string TypeInvalid = "Document.Type.Invalid";
    public const string NotesTooLong = "Document.Notes.TooLong";
    public const string FileRequired = "Document.File.Required";
    public const string FileNameRequired = "Document.File.NameRequired";
    public const string FileNameTooLong = "Document.File.NameTooLong";
    public const string FileEmpty = "Document.File.Empty";
    public const string FileTooLarge = "Document.File.TooLarge";
    public const string FileTypeNotAllowed = "Document.File.TypeNotAllowed";
    public const string FileContentMismatch = "Document.File.ContentMismatch";
}
