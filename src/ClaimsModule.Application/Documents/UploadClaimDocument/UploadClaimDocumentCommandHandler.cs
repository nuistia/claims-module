using AutoMapper;
using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Abstractions.Persistence;
using ClaimsModule.Application.Abstractions.Storage;
using ClaimsModule.Application.Claims;
using ClaimsModule.Application.Messaging;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Claims.Enums;
using ClaimsModule.Domain.Common.Results;
using ClaimsModule.Domain.Documents;
using Microsoft.EntityFrameworkCore;

namespace ClaimsModule.Application.Documents.UploadClaimDocument;

/// <summary>
/// Stores the file, then the <c>ClaimDocuments</c> row; the <c>DOCUMENT_UPLOADED</c> audit entry is written in the same
/// save (spec 13; BR-A-02). Blob storage can't join the SQL transaction, so if the save fails the file is deleted
/// again (decisions.md T7).
/// </summary>
/// <remarks>
/// A document is its own aggregate, so the claim is not loaded or locked; only its status is read, to refuse uploads
/// to Closed or Withdrawn claims (decisions.md B14, B25).
/// </remarks>
internal sealed class UploadClaimDocumentCommandHandler : ICommandHandler<UploadClaimDocumentCommand, DocumentDto>
{
    private readonly IReadDbContext _readDb;
    private readonly IClaimDocumentRepository _documents;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IStorageService _storage;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;
    private readonly IMapper _mapper;
    private readonly DocumentLinks _links;

    public UploadClaimDocumentCommandHandler(
        IReadDbContext readDb,
        IClaimDocumentRepository documents,
        IUnitOfWork unitOfWork,
        IStorageService storage,
        ICurrentUser currentUser,
        TimeProvider timeProvider,
        IMapper mapper,
        DocumentLinks links)
    {
        _readDb = readDb;
        _documents = documents;
        _unitOfWork = unitOfWork;
        _storage = storage;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
        _mapper = mapper;
        _links = links;
    }

    public async Task<Result<DocumentDto>> Handle(UploadClaimDocumentCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var file = request.File ?? throw new ArgumentException("The validator requires a file.", nameof(request));

        var status = await _readDb.Claims
            .Where(c => c.Id == request.ClaimId)
            .Select(c => (ClaimStatus?)c.Status)
            .FirstOrDefaultAsync(cancellationToken);

        if (status is null)
        {
            return ClaimErrors.NotFound(request.ClaimId);
        }

        if (Claim.IsLockedStatus(status.Value))
        {
            return ClaimErrors.Locked;
        }

        string documentName = DocumentFileNames.DisplayName(file.FileName);
        var fileType = FileTypes.Find(documentName, file.ContentType)
            ?? throw new ArgumentException("The validator allows only listed file types.", nameof(request));

        var document = ClaimDocument.Create(
            request.ClaimId,
            request.DocumentType!.Value,
            documentName,
            fileType.ContentType,
            file.Length,
            _currentUser.RequiredUserId(),
            _timeProvider.GetUtcNow(),
            string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            documentId => DocumentFileNames.StoragePath(_currentUser.OrganizationEntityId, request.ClaimId, documentId, documentName));

        file.Content.Position = 0;
        await _storage.UploadAsync(document.BlobPath, file.Content, document.ContentType, cancellationToken);

        _documents.Add(document);
        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Not cancellable: the clean-up must run even when the request was cancelled.
            await _storage.DeleteAsync(document.BlobPath, CancellationToken.None);
            throw;
        }

        var dto = _mapper.Map<DocumentDto>(document);
        await _links.FillAsync([dto], cancellationToken);
        return dto;
    }
}
