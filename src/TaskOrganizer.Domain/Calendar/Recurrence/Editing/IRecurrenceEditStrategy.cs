namespace TaskOrganizer.Domain.Calendar.Recurrence.Editing;

/// <summary>Cómo se aplica una edición o borrado según el alcance elegido.</summary>
public interface IRecurrenceEditStrategy
{
    RecurrenceEditScope Scope { get; }

    /// <summary>
    /// Aplica la edición. <paramref name="details"/> trae los datos completos: para "Solo este" y
    /// "Este y los siguientes" describen esa repetición; para "Toda la serie", la serie entera.
    /// </summary>
    RecurrenceEditResult Edit(CalendarEvent evt, DateTimeOffset originalStart, EventDetails details);

    RecurrenceEditResult Delete(CalendarEvent evt, DateTimeOffset originalStart);

    /// <summary>Excepciones que se perderían al editar (aviso previo), sin modificar nada.</summary>
    int PreviewDiscardedOverrides(CalendarEvent evt, DateTimeOffset originalStart, EventDetails details);
}
