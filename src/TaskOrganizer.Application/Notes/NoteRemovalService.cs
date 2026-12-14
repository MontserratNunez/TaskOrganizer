using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Application.Notes;

/// <summary>Borra una nota y la desvincula de los eventos que la usan (sin confirmar la transacción).</summary>
public sealed class NoteRemovalService(INoteWriter notes, ICalendarEventWriter events)
{
    public async Task RemoveAsync(Note note, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(note);
        foreach (var calendarEvent in await events.GetLinkedToNoteAsync(note.Id, cancellationToken))
        {
            calendarEvent.UnlinkNote(note.Id);
        }

        notes.Remove(note);
    }
}
