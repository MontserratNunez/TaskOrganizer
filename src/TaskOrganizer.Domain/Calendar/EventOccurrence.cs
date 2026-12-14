namespace TaskOrganizer.Domain.Calendar;

/// <summary>Repetición concreta de un evento ya calculada, con excepciones aplicadas.</summary>
public sealed record EventOccurrence(
    Guid EventId,
    DateTimeOffset OriginalStart,
    string Title,
    string? Description,
    DateTimeOffset Start,
    DateTimeOffset End,
    bool IsAllDay,
    bool IsRecurring,
    bool IsModified,
    IReadOnlyList<Guid> LinkedNoteIds);
