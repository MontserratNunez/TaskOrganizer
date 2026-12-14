namespace TaskOrganizer.Domain.Calendar.Recurrence.Editing;

public sealed class EntireSeriesEditStrategy : IRecurrenceEditStrategy
{
    public RecurrenceEditScope Scope => RecurrenceEditScope.EntireSeries;

    public RecurrenceEditResult Edit(CalendarEvent evt, DateTimeOffset originalStart, EventDetails details)
    {
        ArgumentNullException.ThrowIfNull(evt);
        var discarded = evt.EditSeries(details);
        return new RecurrenceEditResult(evt, null, false, discarded);
    }

    public RecurrenceEditResult Delete(CalendarEvent evt, DateTimeOffset originalStart)
    {
        ArgumentNullException.ThrowIfNull(evt);
        return new RecurrenceEditResult(evt, null, true, 0);
    }

    public int PreviewDiscardedOverrides(CalendarEvent evt, DateTimeOffset originalStart, EventDetails details)
    {
        ArgumentNullException.ThrowIfNull(evt);
        return evt.CountOverridesDiscardedByEditSeries(details);
    }
}
