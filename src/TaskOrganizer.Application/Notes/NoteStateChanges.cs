using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Application.Common;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Application.Notes;

public sealed record CompleteNoteCommand(Guid Id);

public sealed class CompleteNoteHandler(INoteWriter notes, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task HandleAsync(CompleteNoteCommand command, CancellationToken cancellationToken)
    {
        var note = await notes.GetRequiredAsync(command.Id, cancellationToken);
        note.Complete(clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

public sealed record PostponeNoteCommand(Guid Id);

public sealed class PostponeNoteHandler(INoteWriter notes, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<NoteDto> HandleAsync(PostponeNoteCommand command, CancellationToken cancellationToken)
    {
        var note = await notes.GetRequiredAsync(command.Id, cancellationToken);
        var tail = await notes.GetZoneTailAsync(note.Priority, NoteStatus.Postponed, note.Id, cancellationToken);
        note.Postpone(tail, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return NoteDto.From(note);
    }
}

public sealed record ResumeNoteCommand(Guid Id);

public sealed class ResumeNoteHandler(INoteWriter notes, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<NoteDto> HandleAsync(ResumeNoteCommand command, CancellationToken cancellationToken)
    {
        var note = await notes.GetRequiredAsync(command.Id, cancellationToken);
        var tail = await notes.GetZoneTailAsync(note.Priority, NoteStatus.Pending, note.Id, cancellationToken);
        note.Resume(tail, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return NoteDto.From(note);
    }
}

public sealed record ReopenNoteCommand(Guid Id);

/// <summary>Reabre una nota del Historial: vuelve al final de las activas de su grupo.</summary>
public sealed class ReopenNoteHandler(INoteWriter notes, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<NoteDto> HandleAsync(ReopenNoteCommand command, CancellationToken cancellationToken)
    {
        var note = await notes.GetRequiredAsync(command.Id, cancellationToken);
        var tail = await notes.GetZoneTailAsync(note.Priority, NoteStatus.Pending, note.Id, cancellationToken);
        note.Reopen(tail, clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return NoteDto.From(note);
    }
}
