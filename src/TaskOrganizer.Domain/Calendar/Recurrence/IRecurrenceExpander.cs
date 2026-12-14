namespace TaskOrganizer.Domain.Calendar.Recurrence;

/// <summary>Calcula bajo demanda las repeticiones de una serie (no se guardan).</summary>
public interface IRecurrenceExpander
{
    /// <summary>
    /// Inicios originales de las repeticiones que solapan con <paramref name="range"/>
    /// (inicio &lt; fin del rango y inicio + duración &gt; inicio del rango), en orden.
    /// </summary>
    IReadOnlyList<DateTimeOffset> GetOccurrenceStarts(
        DateTimeOffset seriesStart, TimeSpan duration, RecurrenceRule rule, TimeZoneInfo zone, DateRange range);

    /// <summary>Indica si <paramref name="candidate"/> es el inicio de una repetición real de la serie.</summary>
    bool IsOccurrence(DateTimeOffset seriesStart, RecurrenceRule rule, TimeZoneInfo zone, DateTimeOffset candidate);

    /// <summary>Número de repeticiones que empiezan estrictamente antes de <paramref name="instant"/>.</summary>
    int CountBefore(DateTimeOffset seriesStart, RecurrenceRule rule, TimeZoneInfo zone, DateTimeOffset instant);
}
