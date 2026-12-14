using FluentValidation;
using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Application.Common;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Application.Notes;

public sealed record UpdateNoteCommand(Guid Id, string Title, string? Description, PriorityLevel Priority);

public sealed class UpdateNoteValidator : AbstractValidator<UpdateNoteCommand>
{
    public UpdateNoteValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(NoteTitle.MaxLength);
        RuleFor(x => x.Description).MaximumLength(Note.MaxDescriptionLength);
        RuleFor(x => x.Priority).IsInEnum();
    }
}

public sealed class UpdateNoteHandler(
    INoteWriter notes, IUnitOfWork unitOfWork, IClock clock, IValidator<UpdateNoteCommand> validator)
{
    public async Task<NoteDto> HandleAsync(UpdateNoteCommand command, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(command, cancellationToken);
        var note = await notes.GetRequiredAsync(command.Id, cancellationToken);
        var now = clock.UtcNow;

        note.Rename(NoteTitle.Create(command.Title), now);
        note.ChangeDescription(command.Description, now);
        if (note.Priority != command.Priority)
        {
            var tail = await notes.GetZoneTailAsync(command.Priority, note.Status, note.Id, cancellationToken);
            note.ChangePriority(command.Priority, tail, now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return NoteDto.From(note);
    }
}
