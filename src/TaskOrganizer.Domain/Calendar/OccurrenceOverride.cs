namespace TaskOrganizer.Domain.Calendar;

/// <summary>
/// Excepción ligera de una repetición (estilo iCalendar RECURRENCE-ID / EXDATE).
/// Los campos nulos heredan el valor de la serie. Una <see cref="Description"/> vacía significa "sin descripción".
/// </summary>
public sealed record OccurrenceOverride(Guid EventId, DateTimeOffset OriginalStart)
{
    public bool IsCancelled { get; init; }

    public string? Title { get; init; }

    public string? Description { get; init; }

    public DateTimeOffset? Start { get; init; }

    public DateTimeOffset? End { get; init; }

    /// <summary>null = hereda las notas de la serie.</summary>
    public IReadOnlyList<Guid>? LinkedNoteIds { get; init; }

    public bool IsEmpty =>
        !IsCancelled && Title is null && Description is null && Start is null && End is null && LinkedNoteIds is null;
}
