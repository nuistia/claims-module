namespace ClaimsModule.Application.Abstractions.Storage;

/// <summary>A time-limited download URL and when it stops working.</summary>
public sealed record DownloadLink(Uri Url, DateTimeOffset ExpiresAt);
