namespace ClaimsModule.Application.Abstractions.Idempotency;

/// <summary>A successful HTTP response, kept so a repeated request gets the same answer.</summary>
/// <param name="StatusCode">For example 201.</param>
/// <param name="ContentType">The response's content type, or null when it has no body (204).</param>
/// <param name="Location">The <c>Location</c> header of a 201, if any.</param>
/// <param name="Body">The response body as text, or null when it has none.</param>
public sealed record StoredResponse(int StatusCode, string? ContentType, string? Location, string? Body);
