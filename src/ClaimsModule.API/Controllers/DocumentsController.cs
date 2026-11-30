using ClaimsModule.Application.Documents;
using ClaimsModule.Application.Documents.GetClaimDocuments;
using ClaimsModule.Application.Documents.GetDocumentDownloadUrl;
using ClaimsModule.Application.Documents.UploadClaimDocument;
using ClaimsModule.Domain.Documents.Enums;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsModule.API.Controllers;

/// <summary>
/// Documents of a claim (spec 10, 13): upload a file, list the files with download links, and get a fresh link for
/// one. The file bytes go to storage; downloads go straight from storage to the browser (BR-D-02).
/// </summary>
[Route("api/claims/{claimId:guid}/documents")]
public sealed class DocumentsController : ApiControllerBase
{
    public DocumentsController(ISender sender)
        : base(sender)
    {
    }

    /// <summary>The claim's documents, newest first, each with a download link that works for one hour.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<DocumentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> List(Guid claimId, CancellationToken cancellationToken) =>
        OkOrProblem(await Sender.Send(new GetClaimDocumentsQuery(claimId), cancellationToken));

    /// <summary>
    /// Uploads a file (multipart form: <c>file</c>, <c>documentType</c>, optional <c>notes</c>). At most 50 MB, and
    /// only PDF, JPEG, PNG, DOCX, XLSX, TXT or CSV, with content that matches the type. Not on Closed or Withdrawn
    /// claims.
    /// </summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(DocumentRules.MaxUploadRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = DocumentRules.MaxUploadRequestBytes)]
    [ProducesResponseType<DocumentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Upload(Guid claimId, [FromForm] UploadDocumentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using var content = request.File?.OpenReadStream();
        var file = request.File is null || content is null
            ? null
            : new UploadedFile(request.File.FileName, request.File.ContentType ?? string.Empty, request.File.Length, content);

        var uploaded = await Sender.Send(
            new UploadClaimDocumentCommand(claimId, request.DocumentType, request.Notes, file), cancellationToken);

        return uploaded.IsSuccess
            ? CreatedAtAction(nameof(List), new { claimId }, uploaded.Value)
            : ProblemFor(uploaded);
    }

    /// <summary>A fresh one-hour download link for one document; the Download button calls this and opens the URL.</summary>
    [HttpGet("{documentId:guid}/download-url")]
    [ProducesResponseType<DocumentDownloadLinkDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DownloadUrl(Guid claimId, Guid documentId, CancellationToken cancellationToken) =>
        OkOrProblem(await Sender.Send(new GetDocumentDownloadUrlQuery(claimId, documentId), cancellationToken));
}

/// <summary>
/// The multipart form of <c>POST /api/claims/{id}/documents</c>. Values are nullable so a missing one reaches the
/// validator (422).
/// </summary>
public sealed class UploadDocumentRequest
{
    public IFormFile? File { get; init; }

    public DocumentType? DocumentType { get; init; }

    public string? Notes { get; init; }
}
