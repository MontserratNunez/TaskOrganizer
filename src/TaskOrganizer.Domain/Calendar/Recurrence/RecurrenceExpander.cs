using TaskOrganizer.Domain.Common;

namespace TaskOrganizer.Domain.Calendar.Recurrence;

/// <summary>
/// Expande reglas conservando la hora de pared en la zona horaria del evento
/// (una reunión a las 10:00 sigue a las 10:00 tras un cambio de horario).
/// </summary>
public sealed class RecurrenceExpander : IRecurrenceExpander
{
    private readonly Dictionary<RecurrenceFrequency, IRecurrenceStrategy> _strategies;

    public RecurrenceExpander()
        : this(
        [
            new DailyRecurrenceStrategy(),
            new WeeklyRecurrenceStrategy(),
            new MonthlyRecurrenceStrategy(),
            new YearlyRecurrenceStrategy(),
        ])
    {
    }

    public RecurrenceExpander(IEnumerable<IRecurrenceStrategy> strategies)
    {
        ArgumentNullException.ThrowIfNull(strategies);
        _strategies = strategies.ToDictionary(s => s.Frequency);
    }

    public IReadOnlyList<DateTimeOffset> GetOccurrenceStarts(
        DateTimeOffset seriesStart, TimeSpan duration, RecurrenceRule rule, TimeZoneInfo zone, DateRange range)
    {
        var result = new List<DateTimeOffset>();
        foreach (var start in Enumerate(seriesStart, rule, zone))
        {
            if (start >= range.End)
            {
                break;
            }

            if (start + duration > range.Start)
            {
                result.Add(start);
            }
        }

        return result;
    }

    public bool IsOccurrence(DateTimeOffset seriesStart, RecurrenceRule rule, TimeZoneInfo zone, DateTimeOffset candidate)
    {
        foreach (var start in Enumerate(seriesStart, rule, zone))
        {
            if (start == candidate)
            {
                return true;
            }

            if (start > candidate)
            {
                return false;
            }
        }

        return false;
    }

    public int CountBefore(DateTimeOffset seriesStart, RecurrenceRule rule, TimeZoneInfo zone, DateTimeOffset instant)
    {
        var count = 0;
        foreach (var start in Enumerate(seriesStart, rule, zone))
        {
            if (start >= instant)
            {
                break;
            }

            count++;
        }

        return count;
    }

    private static DateTimeOffset ToInstant(DateTime local, TimeZoneInfo zone)
    {
        if (zone.IsInvalidTime(local))
        {
            local = local.AddHours(1);
        }

        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }

    private IEnumerable<DateTimeOffset> Enumerate(DateTimeOffset seriesStart, RecurrenceRule rule, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(zone);
        if (!_strategies.TryGetValue(rule.Frequency, out var strategy))
        {
            throw new InvalidRecurrenceException($"No hay estrategia para la frecuencia {rule.Frequency}.");
        }

        var localStart = TimeZoneInfo.ConvertTime(seriesStart, zone).DateTime;
        var index = 0;
        foreach (var local in strategy.GenerateDates(localStart, rule))
        {
            // La primera repetición es siempre el inicio exacto de la serie (también en horas ambiguas).
            var instant = index == 0 ? seriesStart : ToInstant(local, zone);
            if (rule.Until is { } until && instant > until)
            {
                yield break;
            }

            if (rule.Count is { } count && index >= count)
            {
                yield break;
            }

            index++;
            yield return instant;
        }
    }
}
