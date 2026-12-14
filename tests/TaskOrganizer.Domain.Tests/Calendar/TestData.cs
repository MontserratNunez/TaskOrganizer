using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Domain.Calendar.Recurrence;

namespace TaskOrganizer.Domain.Tests.Calendar;

internal static class TestData
{
    public static readonly RecurrenceExpander Expander = new();

    public static DateTimeOffset Utc(int year, int month, int day, int hour = 10, int minute = 0) =>
        new(year, month, day, hour, minute, 0, TimeSpan.Zero);

    public static EventDetails Details(
        DateTimeOffset start,
        RecurrenceRule? rule = null,
        string title = "Reunión",
        int hours = 1,
        string zone = "UTC",
        IReadOnlyCollection<Guid>? notes = null,
        string? description = null) =>
        new(title, description, start, start.AddHours(hours), false, rule, zone, notes);

    public static RecurrenceRule Daily(int interval = 1, int? count = null, DateTimeOffset? until = null) =>
        new(RecurrenceFrequency.Daily, interval, WeekDays.None, until, count);

    public static DateRange Days(DateTimeOffset from, int days) => new(from, from.AddDays(days));

    public static CalendarEvent DailyEvent(DateTimeOffset start, int? count = null, string title = "Reunión") =>
        CalendarEvent.Create(Details(start, Daily(count: count), title));
}
