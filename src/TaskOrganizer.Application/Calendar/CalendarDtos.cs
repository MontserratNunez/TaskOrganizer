using TaskOrganizer.Application.Notes;
using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Domain.Calendar.Recurrence;

namespace TaskOrganizer.Application.Calendar;

public sealed record RecurrenceDto(
    RecurrenceFrequency Frequency,
    int Interval = 1,
    WeekDays DaysOfWeek = WeekDays.None,
    DateTimeOffset? Until = null,
    int? Count = null)
{
    public RecurrenceRule ToDomain() => new(Frequency, Interval, DaysOfWeek, Until, Count);

    public static RecurrenceDto? From(RecurrenceRule? rule) =>
        rule is null ? null : new RecurrenceDto(rule.Frequency, rule.Interval, rule.DaysOfWeek, rule.Until, rule.Count);
}

/// <summary>Datos de entrada de un evento; la zona horaria la aporta <c>IClock</c>.</summary>
public sealed record EventInput(
    string Title,
    string? Description,
    DateTimeOffset Start,
    DateTimeOffset End,
    bool IsAllDay,
    RecurrenceDto? Recurrence,
    IReadOnlyCollection<Guid>? NoteIds)
{
    public EventDetails ToDetails(string timeZoneId) =>
        new(Title, Description, Start, End, IsAllDay, Recurrence?.ToDomain(), timeZoneId, NoteIds);
}

public sealed record EventDto(
    Guid Id,
    string Title,
    string? Description,
    DateTimeOffset Start,
    DateTimeOffset End,
    bool IsAllDay,
    RecurrenceDto? Recurrence,
    string TimeZoneId,
    IReadOnlyList<Guid> NoteIds)
{
    public static EventDto From(CalendarEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        return new EventDto(
            e.Id, e.Title, e.Description, e.Start, e.End, e.IsAllDay, RecurrenceDto.From(e.Recurrence), e.TimeZoneId, e.LinkedNoteIds);
    }
}

public sealed record OccurrenceDto(
    Guid EventId,
    DateTimeOffset OriginalStart,
    string Title,
    string? Description,
    DateTimeOffset Start,
    DateTimeOffset End,
    bool IsAllDay,
    bool IsRecurring,
    bool IsModified,
    IReadOnlyList<Guid> NoteIds)
{
    public static OccurrenceDto From(EventOccurrence o)
    {
        ArgumentNullException.ThrowIfNull(o);
        return new OccurrenceDto(
            o.EventId, o.OriginalStart, o.Title, o.Description, o.Start, o.End, o.IsAllDay, o.IsRecurring, o.IsModified, o.LinkedNoteIds);
    }
}

public sealed record WeekViewDto(
    DateOnly WeekStart,
    IReadOnlyList<OccurrenceDto> Occurrences,
    IReadOnlyList<NoteSummaryDto> Notes);
