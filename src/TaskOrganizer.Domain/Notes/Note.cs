using TaskOrganizer.Domain.Common;

namespace TaskOrganizer.Domain.Notes;

/// <summary>
/// Nota del TODO. Las posiciones de destino (<c>tail</c>) las calcula quien orquesta el caso de uso
/// a partir de la última nota de la zona correspondiente (excluyendo esta nota).
/// </summary>
public sealed class Note
{
    public const int MaxDescriptionLength = 5000;

    // Constructor para la persistencia (EF Core).
    private Note()
    {
        Title = null!;
    }

    private Note(Guid id, NoteTitle title, string? description, PriorityLevel priority, SortPosition position, DateTimeOffset now)
    {
        Id = id;
        Title = title;
        Description = description;
        Priority = priority;
        Status = NoteStatus.Pending;
        SortPosition = position;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; }

    public NoteTitle Title { get; private set; }

    public string? Description { get; private set; }

    public PriorityLevel Priority { get; private set; }

    public NoteStatus Status { get; private set; }

    public SortPosition SortPosition { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public DateTimeOffset? PostponedAt { get; private set; }

    /// <summary>Crea una nota pendiente al final de las activas de su grupo.</summary>
    public static Note Create(NoteTitle title, string? description, PriorityLevel priority, SortPosition? activeZoneTail, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(title);
        EnsureValidPriority(priority);
        return new Note(
            Guid.CreateVersion7(now),
            title,
            NormalizeDescription(description),
            priority,
            SortPositionCalculator.After(activeZoneTail),
            now);
    }

    public void Rename(NoteTitle title, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(title);
        Title = title;
        UpdatedAt = now;
    }

    public void ChangeDescription(string? description, DateTimeOffset now)
    {
        Description = NormalizeDescription(description);
        UpdatedAt = now;
    }

    /// <summary>Cambia la prioridad (edición) colocando la nota al final de su misma zona en el grupo destino.</summary>
    public void ChangePriority(PriorityLevel priority, SortPosition? targetZoneTail, DateTimeOffset now)
    {
        EnsureValidPriority(priority);
        EnsureNotCompleted("cambiar la prioridad de");
        if (priority == Priority)
        {
            return;
        }

        Priority = priority;
        SortPosition = SortPositionCalculator.After(targetZoneTail);
        UpdatedAt = now;
    }

    /// <summary>
    /// Mueve la nota (drag and drop) entre las vecinas indicadas, posiblemente a otro grupo.
    /// La nota permanece en su zona (activas o pospuestas).
    /// </summary>
    public MoveOutcome MoveTo(PriorityLevel targetPriority, Note? previous, Note? next, DateTimeOffset now)
    {
        EnsureValidPriority(targetPriority);
        if (Status == NoteStatus.Completed)
        {
            throw new InvalidNoteMoveException("Una nota completada no se puede mover.");
        }

        EnsureNeighbour(previous, targetPriority);
        EnsureNeighbour(next, targetPriority);

        var position = SortPositionCalculator.Between(previous?.SortPosition, next?.SortPosition);
        if (position is null)
        {
            return MoveOutcome.NeedsRebalance;
        }

        Priority = targetPriority;
        SortPosition = position.Value;
        UpdatedAt = now;
        return MoveOutcome.Moved;
    }

    /// <summary>Asigna una posición tras renumerar la zona.</summary>
    public void Reposition(SortPosition position, DateTimeOffset now)
    {
        SortPosition = position;
        UpdatedAt = now;
    }

    /// <summary>Pending → Postponed, al final de las pospuestas del grupo.</summary>
    public void Postpone(SortPosition? postponedZoneTail, DateTimeOffset now)
    {
        EnsureStatus(NoteStatus.Pending, "posponer");
        Status = NoteStatus.Postponed;
        PostponedAt = now;
        SortPosition = SortPositionCalculator.After(postponedZoneTail);
        UpdatedAt = now;
    }

    /// <summary>Postponed → Pending, al final de las activas del grupo.</summary>
    public void Resume(SortPosition? activeZoneTail, DateTimeOffset now)
    {
        EnsureStatus(NoteStatus.Postponed, "reanudar");
        Status = NoteStatus.Pending;
        PostponedAt = null;
        SortPosition = SortPositionCalculator.After(activeZoneTail);
        UpdatedAt = now;
    }

    /// <summary>Pending/Postponed → Completed.</summary>
    public void Complete(DateTimeOffset now)
    {
        EnsureNotCompleted("completar");
        Status = NoteStatus.Completed;
        CompletedAt = now;
        PostponedAt = null;
        UpdatedAt = now;
    }

    /// <summary>Completed → Pending, al final de las activas del grupo.</summary>
    public void Reopen(SortPosition? activeZoneTail, DateTimeOffset now)
    {
        EnsureStatus(NoteStatus.Completed, "reabrir");
        Status = NoteStatus.Pending;
        CompletedAt = null;
        SortPosition = SortPositionCalculator.After(activeZoneTail);
        UpdatedAt = now;
    }

    private static string? NormalizeDescription(string? description)
    {
        var trimmed = description?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > MaxDescriptionLength)
        {
            throw new DomainException($"La descripción no puede superar {MaxDescriptionLength} caracteres.");
        }

        return trimmed;
    }

    private static void EnsureValidPriority(PriorityLevel priority)
    {
        if (!Enum.IsDefined(priority))
        {
            throw new DomainException("Prioridad no válida.");
        }
    }

    private void EnsureNeighbour(Note? neighbour, PriorityLevel targetPriority)
    {
        if (neighbour is null)
        {
            return;
        }

        if (neighbour.Id == Id)
        {
            throw new InvalidNoteMoveException("Una nota no puede ser vecina de sí misma.");
        }

        if (neighbour.Priority != targetPriority || neighbour.Status != Status)
        {
            throw new InvalidNoteMoveException("Las vecinas deben pertenecer al grupo y zona de destino.");
        }
    }

    private void EnsureStatus(NoteStatus expected, string action)
    {
        if (Status != expected)
        {
            throw new DomainException($"No se puede {action} una nota en estado {Status}.");
        }
    }

    private void EnsureNotCompleted(string action)
    {
        if (Status == NoteStatus.Completed)
        {
            throw new DomainException($"No se puede {action} una nota completada.");
        }
    }
}
