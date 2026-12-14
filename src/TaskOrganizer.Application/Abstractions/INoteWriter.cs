using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Application.Abstractions;

/// <summary>Acceso a notas para modificarlas. Los cambios se confirman con <see cref="IUnitOfWork"/>.</summary>
public interface INoteWriter
{
    Task<Note?> GetAsync(Guid id, CancellationToken cancellationToken);

    void Add(Note note);

    void Remove(Note note);

    /// <summary>Posición de la última nota de la zona (grupo + estado), o null si está vacía.</summary>
    Task<SortPosition?> GetZoneTailAsync(
        PriorityLevel priority, NoteStatus status, Guid? excludeNoteId, CancellationToken cancellationToken);

    /// <summary>Notas de la zona ordenadas por posición.</summary>
    Task<IReadOnlyList<Note>> GetZoneAsync(PriorityLevel priority, NoteStatus status, CancellationToken cancellationToken);
}
