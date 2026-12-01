using ClaimsModule.Application.Abstractions.Idempotency;
using ClaimsModule.Domain.Common;
using ClaimsModule.Persistence.Idempotency.Enums;

namespace ClaimsModule.Persistence.Idempotency;

/// <summary>
/// One row of <c>IdempotentRequests</c>: a write request sent with an <c>Idempotency-Key</c> header
/// (ARCHITECTURE.md, section 4.10; decisions.md B26). A storage detail of the API, not a domain concept, so it lives
/// here; it still derives from <see cref="Entity"/>, so it gets the tenant, soft-delete and audit columns (spec 15.1).
/// </summary>
internal sealed class IdempotentRequest : Entity
{
    /// <summary>The longest key a client may send; the column is sized to it.</summary>
    public const int KeyMaxLength = IdempotencyKeyRules.MaxLength;

    /// <summary>A SHA-256 hash written as 64 hexadecimal characters.</summary>
    public const int RequestHashLength = 64;

    /// <summary>Room for a content type with parameters, such as <c>application/json; charset=utf-8</c>.</summary>
    public const int ContentTypeMaxLength = 255;

    /// <summary>The longest <c>Location</c> header stored; ours are short relative URLs.</summary>
    public const int LocationMaxLength = 2048;

    public IdempotentRequest(Guid userId, string idempotencyKey, string requestHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(requestHash);

        UserId = userId;
        IdempotencyKey = idempotencyKey;
        RequestHash = requestHash;
        Status = IdempotentRequestStatus.InProgress;
    }

    // For EF Core.
    private IdempotentRequest()
    {
        IdempotencyKey = string.Empty;
        RequestHash = string.Empty;
    }

    /// <summary>The user who sent the key; keys are scoped per user within the organisation.</summary>
    public Guid UserId { get; private set; }

    public string IdempotencyKey { get; private set; }

    /// <summary>Identifies the request (method, path and body), so a reused key with a different request is caught.</summary>
    public string RequestHash { get; private set; }

    public IdempotentRequestStatus Status { get; private set; }

    public int? ResponseStatusCode { get; private set; }

    public string? ResponseContentType { get; private set; }

    public string? ResponseLocation { get; private set; }

    public string? ResponseBody { get; private set; }

    public void Complete(StoredResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        Status = IdempotentRequestStatus.Completed;
        ResponseStatusCode = response.StatusCode;
        ResponseContentType = response.ContentType;
        ResponseLocation = response.Location;
        ResponseBody = response.Body;
    }

    public StoredResponse ToStoredResponse() =>
        new(ResponseStatusCode ?? throw new InvalidOperationException("The request has no stored response yet."),
            ResponseContentType, ResponseLocation, ResponseBody);
}
