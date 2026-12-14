using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Domain.Calendar.Recurrence;

namespace TaskOrganizer.Application.Calendar;

public sealed record GetWeekViewQuery(DateOnly WeekStart);

/// <summary>Una sola lectura de eventos; la expansión de repeticiones y excepciones se hace en memoria.</summary>
public sealed class GetWeekViewHandler(
    ICalendarEventReader events, INoteReader notes, IRecurrenceExpander expander, IClock clock)
{
    public async Task<WeekViewDto> HandleAsync(GetWeekViewQuery query, CancellationToken cancellationToken)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(clock.TimeZoneId);
        var range = new DateRange(StartOfDay(query.WeekStart, zone), StartOfDay(query.WeekStart.AddDays(7), zone));

        var occurrences = (await events.GetEventsForRangeAsync(range, cancellationToken))
            .SelectMany(e => e.GetOccurrences(range, expander))
            .OrderBy(o => o.Start)
            .ThenBy(o => o.Title, StringComparer.CurrentCulture)
            .Select(OccurrenceDto.From)
            .ToList();

        var noteIds = occurrences.SelectMany(o => o.NoteIds).Distinct().ToList();
        var summaries = noteIds.Count == 0 ? [] : await notes.GetSummariesAsync(noteIds, cancellationToken);
        return new WeekViewDto(query.WeekStart, occurrences, summaries);
    }

    private static DateTimeOffset StartOfDay(DateOnly day, TimeZoneInfo zone)
    {
        var local = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(local))
        {
            local = local.AddHours(1);
        }

        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }
}
