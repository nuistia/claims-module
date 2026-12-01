namespace ClaimsModule.Application.Documents;

/// <summary>
/// The upload allowlist (spec 13: PDF, JPEG, PNG, DOCX, XLSX, TXT, CSV) and the checks that a file is what it claims
/// to be: the extension must belong to the declared MIME type, and a binary file must start with its type's magic
/// bytes (decisions.md B25).
/// </summary>
public static class FileTypes
{
    public const string Pdf = "application/pdf";
    public const string Jpeg = "image/jpeg";
    public const string Png = "image/png";
    public const string Docx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    public const string Xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string Text = "text/plain";
    public const string Csv = "text/csv";

    /// <summary>What Windows browsers send for a .csv file when Excel is installed.</summary>
    public const string ExcelCsvAlias = "application/vnd.ms-excel";

    // "%PDF-"
    private static readonly byte[] PdfSignature = [0x25, 0x50, 0x44, 0x46, 0x2D];
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    // DOCX and XLSX are ZIP packages, which start with "PK\x03\x04".
    private static readonly byte[] ZipSignature = [0x50, 0x4B, 0x03, 0x04];

    public static readonly IReadOnlyList<AllowedFileType> Allowed =
    [
        new(Pdf, [".pdf"], [], PdfSignature),
        new(Jpeg, [".jpg", ".jpeg"], [], JpegSignature),
        new(Png, [".png"], [], PngSignature),
        new(Docx, [".docx"], [], ZipSignature),
        new(Xlsx, [".xlsx"], [], ZipSignature),
        new(Text, [".txt"], [], []),
        new(Csv, [".csv"], [ExcelCsvAlias], []),
    ];

    /// <summary>The extensions users may upload, for error messages.</summary>
    public static string AllowedExtensionsText =>
        string.Join(", ", Allowed.SelectMany(t => t.Extensions));

    /// <summary>
    /// The allowlist entry for this file, or null when the extension isn't allowed or doesn't belong to the declared
    /// MIME type. Parameters such as <c>; charset=utf-8</c> are ignored.
    /// </summary>
    public static AllowedFileType? Find(string fileName, string declaredContentType)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(declaredContentType);

        string extension = Path.GetExtension(fileName);
        string mediaType = declaredContentType.Split(';')[0].Trim();

        return Allowed.FirstOrDefault(t =>
            t.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase) && t.Accepts(mediaType));
    }

    /// <summary>
    /// Whether the content starts with the type's magic bytes. Types without a signature always pass. Reads only the
    /// first bytes and puts the stream back at the start, so it must be seekable.
    /// </summary>
    public static async Task<bool> HasExpectedSignatureAsync(
        Stream content, AllowedFileType fileType, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(fileType);

        if (fileType.Signature.Count == 0)
        {
            return true;
        }

        if (!content.CanSeek)
        {
            throw new ArgumentException("The upload stream must be seekable to check its signature.", nameof(content));
        }

        var header = new byte[fileType.Signature.Count];
        content.Position = 0;
        int read = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        content.Position = 0;

        return read == header.Length && header.AsSpan().SequenceEqual(fileType.Signature.ToArray());
    }
}
