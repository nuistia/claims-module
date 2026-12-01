using ClaimsModule.Domain.Documents;
using FluentValidation;

namespace ClaimsModule.Application.Documents.UploadClaimDocument;

/// <summary>
/// The upload rules of spec 13: a document type, at most 50 MB, a type on the allowlist whose extension matches the
/// declared MIME type, and, for binary types, content that starts with that type's magic bytes (decisions.md B25).
/// </summary>
internal sealed class UploadClaimDocumentCommandValidator : AbstractValidator<UploadClaimDocumentCommand>
{
    public UploadClaimDocumentCommandValidator()
    {
        RuleFor(c => c.DocumentType)
            .NotNull()
            .WithErrorCode(DocumentErrorCodes.TypeRequired)
            .WithMessage("Choose a document type.")
            .IsInEnum()
            .WithErrorCode(DocumentErrorCodes.TypeInvalid)
            .WithMessage("Invalid document type.");

        RuleFor(c => c.Notes)
            .Must(notes => notes is null || notes.Trim().Length <= ClaimDocument.NotesMaxLength)
            .WithErrorCode(DocumentErrorCodes.NotesTooLong)
            .WithMessage($"Notes can be at most {ClaimDocument.NotesMaxLength} characters.");

        RuleFor(c => c.File)
            .NotNull()
            .WithErrorCode(DocumentErrorCodes.FileRequired)
            .WithMessage("Choose a file to upload.");

        // One message per file, in the order a user would fix them; the signature is read only when the rest is fine.
        RuleFor(c => c.File!)
            .CustomAsync(CheckFileAsync)
            .When(c => c.File is not null);
    }

    private static async Task CheckFileAsync(
        UploadedFile file, ValidationContext<UploadClaimDocumentCommand> context, CancellationToken cancellationToken)
    {
        string displayName = DocumentFileNames.DisplayName(file.FileName);
        if (displayName.Length == 0)
        {
            AddFailure(context, DocumentErrorCodes.FileNameRequired, "The file has no name.");
            return;
        }

        if (displayName.Length > ClaimDocument.DocumentNameMaxLength)
        {
            AddFailure(context, DocumentErrorCodes.FileNameTooLong,
                $"The file name can be at most {ClaimDocument.DocumentNameMaxLength} characters.");
            return;
        }

        if (file.Length <= 0)
        {
            AddFailure(context, DocumentErrorCodes.FileEmpty, "The file is empty.");
            return;
        }

        if (file.Length > DocumentRules.MaxFileSizeBytes)
        {
            AddFailure(context, DocumentErrorCodes.FileTooLarge,
                $"The file can be at most {DocumentRules.MaxFileSizeMegabytes} MB.");
            return;
        }

        var fileType = FileTypes.Find(displayName, file.ContentType);
        if (fileType is null)
        {
            AddFailure(context, DocumentErrorCodes.FileTypeNotAllowed,
                $"This file type isn't allowed. Allowed types: {FileTypes.AllowedExtensionsText}.");
            return;
        }

        if (!await FileTypes.HasExpectedSignatureAsync(file.Content, fileType, cancellationToken))
        {
            AddFailure(context, DocumentErrorCodes.FileContentMismatch,
                "The file's content doesn't match its type.");
        }
    }

    private static void AddFailure(ValidationContext<UploadClaimDocumentCommand> context, string code, string message) =>
        context.AddFailure(new FluentValidation.Results.ValidationFailure(nameof(UploadClaimDocumentCommand.File), message)
        {
            ErrorCode = code,
        });
}
