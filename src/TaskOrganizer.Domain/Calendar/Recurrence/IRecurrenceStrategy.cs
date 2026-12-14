namespace TaskOrganizer.Domain.Calendar.Recurrence;

/// <summary>Genera las fechas locales (hora de pared) de una frecuencia concreta, sin límite de fin.</summary>
public interface IRecurrenceStrategy
{
    RecurrenceFrequency Frequency { get; }

    /// <summary>Secuencia ascendente que empieza en <paramref name="start"/> (primera repetición).</summary>
    IEnumerable<DateTime> GenerateDates(DateTime start, RecurrenceRule rule);
}
