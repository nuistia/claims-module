using ClaimsModule.Domain.Claims;
using FluentValidation;

namespace ClaimsModule.Application.Claims.UpdateNotes;

internal sealed class UpdateClaimNotesCommandValidator : AbstractValidator<UpdateClaimNotesCommand>
{
    public UpdateClaimNotesCommandValidator()
    {
        // The domain stores the trimmed text, so surrounding spaces don't count towards the limit.
        RuleFor(c => c.Notes)
            .Must(notes => notes is null || notes.Trim().Length <= Claim.NotesMaxLength)
            .WithErrorCode("Claim.Notes.TooLong")
            .WithMessage($"Notes can be at most {Claim.NotesMaxLength} characters.");
    }
}
