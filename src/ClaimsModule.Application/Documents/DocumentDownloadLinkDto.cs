namespace ClaimsModule.Application.Documents;

/// <summary>A fresh download link for one document (BR-D-02: 1-hour TTL).</summary>
public sealed record DocumentDownloadLinkDto(Uri Url, DateTimeOffset ExpiresAt);
