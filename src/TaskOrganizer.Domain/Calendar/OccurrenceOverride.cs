namespace TaskOrganizer.Domain.Calendar;

/// <summary>
/// Excepción ligera de una repetición (estilo iCalendar RECURRENCE-ID / EXDATE).
/// Los campos nulos heredan el valor de la serie. Una <see cref="Description"/> vacía significa "sin descripción".
/// Es una clase mutable solo dentro del dominio: <see cref="CalendarEvent"/> la modifica en el sitio
/// para que la persistencia vea una actualización y no un borrado más un alta con la misma clave.
/// </summary>
public sealed class OccurrenceOverride
{
    public OccurrenceOverride(Guid eventId, DateTimeOffset originalStart)
    {
        EventId = eventId;
        OriginalStart = originalStart;
    }

    public Guid EventId { get; private set; }

    public DateTimeOffset OriginalStart { get; private set; }

    public bool IsCancelled { get; internal set; }

    public string? Title { get; internal set; }

    public string? Description { get; internal set; }

    public DateTimeOffset? Start { get; internal set; }

    public DateTimeOffset? End { get; internal set; }

    /// <summary>null = hereda las notas de la serie.</summary>
    public IReadOnlyList<Guid>? LinkedNoteIds { get; internal set; }

    public bool IsEmpty =>
        !IsCancelled && Title is null && Description is null && Start is null && End is null && LinkedNoteIds is null;

    internal OccurrenceOverride CopyFor(Guid eventId)
    {
        var copy = new OccurrenceOverride(eventId, OriginalStart);
        copy.CopyValuesFrom(this);
        return copy;
    }

    internal void CopyValuesFrom(OccurrenceOverride other)
    {
        IsCancelled = other.IsCancelled;
        Title = other.Title;
        Description = other.Description;
        Start = other.Start;
        End = other.End;
        LinkedNoteIds = other.LinkedNoteIds is null ? null : [.. other.LinkedNoteIds];
    }
}
