namespace ClaimsModule.Application.Documents;

/// <summary>Limits for claim documents (spec 13; ARCHITECTURE.md, section 4.7).</summary>
public static class DocumentRules
{
    private const long BytesPerMegabyte = 1024 * 1024;

    /// <summary>The largest file in megabytes: spec 13 asks for "a reasonable 50 MB limit".</summary>
    public const int MaxFileSizeMegabytes = 50;

    public const long MaxFileSizeBytes = MaxFileSizeMegabytes * BytesPerMegabyte;

    /// <summary>
    /// Room for the multipart boundaries and the other form fields on top of the file, so a file just over the limit
    /// still reaches the validator (422) instead of being cut off by the server (413).
    /// </summary>
    public const long MultipartOverheadBytes = BytesPerMegabyte;

    /// <summary>The largest upload request the API reads.</summary>
    public const long MaxUploadRequestBytes = MaxFileSizeBytes + MultipartOverheadBytes;

    /// <summary>How long a download link works (BR-D-02: 1-hour TTL).</summary>
    public static readonly TimeSpan DownloadLinkLifetime = TimeSpan.FromHours(1);
}
