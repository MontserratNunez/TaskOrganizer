namespace TaskOrganizer.Domain.Calendar.Recurrence;

internal static class RecurrenceLimits
{
    /// <summary>Evita desbordar <see cref="DateTime.MaxValue"/> en secuencias infinitas.</summary>
    public const int MaxYear = 9990;
}

public sealed class DailyRecurrenceStrategy : IRecurrenceStrategy
{
    public RecurrenceFrequency Frequency => RecurrenceFrequency.Daily;

    public IEnumerable<DateTime> GenerateDates(DateTime start, RecurrenceRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        for (long k = 0; ; k += rule.Interval)
        {
            var date = start.Date.AddDays(k);
            if (date.Year >= RecurrenceLimits.MaxYear)
            {
                yield break;
            }

            yield return date + start.TimeOfDay;
        }
    }
}

public sealed class WeeklyRecurrenceStrategy : IRecurrenceStrategy
{
    public RecurrenceFrequency Frequency => RecurrenceFrequency.Weekly;

    public IEnumerable<DateTime> GenerateDates(DateTime start, RecurrenceRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var days = rule.DaysOfWeek == WeekDays.None ? start.DayOfWeek.ToWeekDays() : rule.DaysOfWeek;
        var firstMonday = start.Date.AddDays(-(((int)start.DayOfWeek + 6) % 7));

        for (long week = 0; ; week += rule.Interval)
        {
            var monday = firstMonday.AddDays(7 * week);
            if (monday.Year >= RecurrenceLimits.MaxYear)
            {
                yield break;
            }

            for (var i = 0; i < 7; i++)
            {
                var date = monday.AddDays(i);
                if (!days.Includes(date.DayOfWeek))
                {
                    continue;
                }

                var occurrence = date + start.TimeOfDay;
                if (occurrence >= start)
                {
                    yield return occurrence;
                }
            }
        }
    }
}

/// <summary>Mensual: conserva el día del inicio; si el mes no lo tiene (p. ej. 31), usa el último día del mes.</summary>
public sealed class MonthlyRecurrenceStrategy : IRecurrenceStrategy
{
    public RecurrenceFrequency Frequency => RecurrenceFrequency.Monthly;

    public IEnumerable<DateTime> GenerateDates(DateTime start, RecurrenceRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var firstOfMonth = new DateTime(start.Year, start.Month, 1);
        for (long k = 0; ; k += rule.Interval)
        {
            var month = firstOfMonth.AddMonths(checked((int)k));
            if (month.Year >= RecurrenceLimits.MaxYear)
            {
                yield break;
            }

            var day = Math.Min(start.Day, DateTime.DaysInMonth(month.Year, month.Month));
            yield return new DateTime(month.Year, month.Month, day) + start.TimeOfDay;
        }
    }
}

/// <summary>Anual: el 29 de febrero cae el 28 en los años no bisiestos.</summary>
public sealed class YearlyRecurrenceStrategy : IRecurrenceStrategy
{
    public RecurrenceFrequency Frequency => RecurrenceFrequency.Yearly;

    public IEnumerable<DateTime> GenerateDates(DateTime start, RecurrenceRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        for (long k = 0; ; k += rule.Interval)
        {
            var year = start.Year + k;
            if (year >= RecurrenceLimits.MaxYear)
            {
                yield break;
            }

            var day = Math.Min(start.Day, DateTime.DaysInMonth((int)year, start.Month));
            yield return new DateTime((int)year, start.Month, day) + start.TimeOfDay;
        }
    }
}
