using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Application.Common;

namespace TaskOrganizer.Application.Notes;

public sealed record DeleteNoteCommand(Guid Id);

/// <summary>Borra una nota del TODO. El "Deshacer" lo gestiona la UI retrasando esta llamada.</summary>
public sealed class DeleteNoteHandler(INoteWriter notes, NoteRemovalService removal, IUnitOfWork unitOfWork)
{
    public async Task HandleAsync(DeleteNoteCommand command, CancellationToken cancellationToken)
    {
        var note = await notes.GetRequiredAsync(command.Id, cancellationToken);
        await removal.RemoveAsync(note, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
