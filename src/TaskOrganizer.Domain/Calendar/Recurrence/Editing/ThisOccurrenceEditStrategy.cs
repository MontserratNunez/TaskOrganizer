namespace TaskOrganizer.Domain.Calendar.Recurrence.Editing;

public sealed class ThisOccurrenceEditStrategy(IRecurrenceExpander expander) : IRecurrenceEditStrategy
{
    public RecurrenceEditScope Scope => RecurrenceEditScope.ThisOccurrence;

    public RecurrenceEditResult Edit(CalendarEvent evt, DateTimeOffset originalStart, EventDetails details)
    {
        ArgumentNullException.ThrowIfNull(evt);
        evt.EditOccurrence(originalStart, details, expander);
        return new RecurrenceEditResult(evt, null, false, 0);
    }

    public RecurrenceEditResult Delete(CalendarEvent evt, DateTimeOffset originalStart)
    {
        ArgumentNullException.ThrowIfNull(evt);
        evt.CancelOccurrence(originalStart, expander);
        return new RecurrenceEditResult(evt, null, false, 0);
    }

    public int PreviewDiscardedOverrides(CalendarEvent evt, DateTimeOffset originalStart, EventDetails details) => 0;
}
