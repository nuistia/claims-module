namespace ClaimsModule.Application.Documents;

/// <summary>
/// An uploaded file as the Application layer sees it, without ASP.NET Core types. The API owns the stream and
/// disposes it; it must be seekable, so the validator can read the first bytes and rewind.
/// </summary>
/// <param name="FileName">The name the browser sent, possibly with a folder part.</param>
/// <param name="ContentType">The MIME type the browser declared.</param>
/// <param name="Length">The size in bytes.</param>
/// <param name="Content">The file's bytes.</param>
public sealed record UploadedFile(string FileName, string ContentType, long Length, Stream Content);
