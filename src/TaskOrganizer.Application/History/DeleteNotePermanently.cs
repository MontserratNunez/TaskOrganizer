using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Application.Common;
using TaskOrganizer.Application.Notes;
using TaskOrganizer.Domain.Common;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Application.History;

public sealed record DeleteNotePermanentlyCommand(Guid Id);

/// <summary>Borrado definitivo desde el Historial (solo notas completadas).</summary>
public sealed class DeleteNotePermanentlyHandler(INoteWriter notes, NoteRemovalService removal, IUnitOfWork unitOfWork)
{
    public async Task HandleAsync(DeleteNotePermanentlyCommand command, CancellationToken cancellationToken)
    {
        var note = await notes.GetRequiredAsync(command.Id, cancellationToken);
        if (note.Status != NoteStatus.Completed)
        {
            throw new DomainException("Solo se pueden borrar definitivamente notas completadas.");
        }

        await removal.RemoveAsync(note, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
