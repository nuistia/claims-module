using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace ClaimsModule.API.Idempotency;

/// <summary>
/// A SHA-256 hash of what a write request asks for: method, path, query and body. A reused <c>Idempotency-Key</c> with
/// a different fingerprint is a client error (decisions.md B26).
/// </summary>
/// <remarks>
/// A multipart form is hashed field by field and file by file, not as raw bytes: the browser picks a new random
/// boundary each time it sends a form, so the same upload would otherwise never match its retry.
/// </remarks>
internal static class RequestFingerprint
{
    /// <summary>81,920 bytes: the buffer size <see cref="Stream.CopyToAsync(Stream)"/> uses, below the large object heap.</summary>
    private const int BufferSize = 81_920;

    public static async Task<string> ComputeAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendText(hash, request.Method);
        AppendText(hash, request.Path.Value ?? string.Empty);
        AppendText(hash, request.QueryString.Value ?? string.Empty);

        if (request.HasFormContentType)
        {
            await AppendFormAsync(hash, request, cancellationToken);
        }
        else
        {
            // Buffering lets model binding read the body again after us.
            request.EnableBuffering();
            await AppendStreamAsync(hash, request.Body, cancellationToken);
            request.Body.Position = 0;
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static async Task AppendFormAsync(IncrementalHash hash, HttpRequest request, CancellationToken cancellationToken)
    {
        // ASP.NET Core keeps the parsed form, so model binding reuses it instead of reading the body again.
        var form = await request.ReadFormAsync(cancellationToken);

        foreach (var field in form.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            AppendText(hash, field.Key);
            AppendText(hash, field.Value.ToString());
        }

        foreach (var file in form.Files.OrderBy(f => f.Name, StringComparer.Ordinal).ThenBy(f => f.FileName, StringComparer.Ordinal))
        {
            AppendText(hash, file.Name);
            AppendText(hash, file.FileName);
            AppendText(hash, file.ContentType ?? string.Empty);
            await using var content = file.OpenReadStream();
            await AppendStreamAsync(hash, content, cancellationToken);
        }
    }

    /// <summary>Each part is prefixed with its length, so ("ab", "c") and ("a", "bc") hash differently.</summary>
    private static void AppendText(IncrementalHash hash, string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        AppendLength(hash, bytes.Length);
        hash.AppendData(bytes);
    }

    private static async Task AppendStreamAsync(IncrementalHash hash, Stream stream, CancellationToken cancellationToken)
    {
        // The stream's own hash goes in as one part, so its length can't blur into the next part.
        using var streamHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[BufferSize];
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            streamHash.AppendData(buffer, 0, read);
        }

        byte[] digest = streamHash.GetHashAndReset();
        AppendLength(hash, digest.Length);
        hash.AppendData(digest);
    }

    private static void AppendLength(IncrementalHash hash, int length)
    {
        Span<byte> prefix = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(prefix, length);
        hash.AppendData(prefix);
    }
}
