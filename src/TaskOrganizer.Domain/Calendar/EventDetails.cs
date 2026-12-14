using TaskOrganizer.Domain.Calendar.Recurrence;

namespace TaskOrganizer.Domain.Calendar;

/// <summary>Datos completos de un evento, usados para crear y editar.</summary>
public sealed record EventDetails(
    string Title,
    string? Description,
    DateTimeOffset Start,
    DateTimeOffset End,
    bool IsAllDay,
    RecurrenceRule? Recurrence,
    string TimeZoneId,
    IReadOnlyCollection<Guid>? NoteIds = null);
