using TaskOrganizer.Application.Notes;

namespace TaskOrganizer.Web.Components.Board;

/// <summary>Lo único que una tarjeta necesita del tablero.</summary>
public interface INoteCardActions
{
    void BeginEdit(Guid noteId);

    void CancelEdit();

    Task SaveAsync(NoteDto note, NoteFormModel form);

    Task CompleteAsync(NoteDto note);

    Task TogglePostponedAsync(NoteDto note);

    void Delete(NoteDto note);
}
