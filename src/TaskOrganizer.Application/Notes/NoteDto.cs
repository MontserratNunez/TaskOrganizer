using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Application.Notes;

public sealed record NoteDto(
    Guid Id,
    string Title,
    string? Description,
    PriorityLevel Priority,
    NoteStatus Status,
    long SortPosition,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? PostponedAt)
{
    public static NoteDto From(Note note)
    {
        ArgumentNullException.ThrowIfNull(note);
        return new NoteDto(
            note.Id,
            note.Title.Value,
            note.Description,
            note.Priority,
            note.Status,
            note.SortPosition.Value,
            note.CreatedAt,
            note.CompletedAt,
            note.PostponedAt);
    }
}

/// <summary>Notas de un grupo de prioridad: activas primero y pospuestas debajo, cada zona por posición.</summary>
public sealed record BoardGroupDto(PriorityLevel Priority, IReadOnlyList<NoteDto> Active, IReadOnlyList<NoteDto> Postponed);

/// <summary>Siempre trae los cuatro grupos, en orden Urgente, Medio, Bajo, Sin prioridad.</summary>
public sealed record NotesBoardDto(IReadOnlyList<BoardGroupDto> Groups);

public sealed record NoteSummaryDto(Guid Id, string Title, PriorityLevel Priority, NoteStatus Status);
