using FluentValidation;
using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Application.Notes;

public sealed record CreateNoteCommand(string Title, string? Description, PriorityLevel Priority);

public sealed class CreateNoteValidator : AbstractValidator<CreateNoteCommand>
{
    public CreateNoteValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(NoteTitle.MaxLength);
        RuleFor(x => x.Description).MaximumLength(Note.MaxDescriptionLength);
        RuleFor(x => x.Priority).IsInEnum();
    }
}

public sealed class CreateNoteHandler(
    INoteWriter notes, IUnitOfWork unitOfWork, IClock clock, IValidator<CreateNoteCommand> validator)
{
    public async Task<NoteDto> HandleAsync(CreateNoteCommand command, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(command, cancellationToken);
        var tail = await notes.GetZoneTailAsync(command.Priority, NoteStatus.Pending, null, cancellationToken);
        var note = Note.Create(NoteTitle.Create(command.Title), command.Description, command.Priority, tail, clock.UtcNow);
        notes.Add(note);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return NoteDto.From(note);
    }
}
