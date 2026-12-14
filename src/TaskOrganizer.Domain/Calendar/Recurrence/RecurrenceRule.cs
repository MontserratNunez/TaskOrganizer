using TaskOrganizer.Domain.Common;

namespace TaskOrganizer.Domain.Calendar.Recurrence;

/// <summary>Regla de repetición (value object). <see cref="Until"/> y <see cref="Count"/> son excluyentes.</summary>
public sealed record RecurrenceRule
{
    public RecurrenceRule(
        RecurrenceFrequency frequency,
        int interval = 1,
        WeekDays daysOfWeek = WeekDays.None,
        DateTimeOffset? until = null,
        int? count = null)
    {
        if (!Enum.IsDefined(frequency))
        {
            throw new InvalidRecurrenceException("Frecuencia no válida.");
        }

        if (interval < 1)
        {
            throw new InvalidRecurrenceException("El intervalo debe ser al menos 1.");
        }

        if (daysOfWeek != WeekDays.None && frequency != RecurrenceFrequency.Weekly)
        {
            throw new InvalidRecurrenceException("Los días de la semana solo aplican a la frecuencia semanal.");
        }

        if (until is not null && count is not null)
        {
            throw new InvalidRecurrenceException("La regla no puede tener fecha final y número de repeticiones a la vez.");
        }

        if (count is < 1)
        {
            throw new InvalidRecurrenceException("El número de repeticiones debe ser al menos 1.");
        }

        Frequency = frequency;
        Interval = interval;
        DaysOfWeek = daysOfWeek;
        Until = until;
        Count = count;
    }

    public RecurrenceFrequency Frequency { get; }

    public int Interval { get; }

    /// <summary>Solo semanal. <see cref="WeekDays.None"/> = el día de la semana del inicio de la serie.</summary>
    public WeekDays DaysOfWeek { get; }

    public DateTimeOffset? Until { get; }

    public int? Count { get; }

    /// <summary>Copia de la regla con otro fin.</summary>
    public RecurrenceRule WithEnd(DateTimeOffset? until, int? count) =>
        new(Frequency, Interval, DaysOfWeek, until, count);
}
