namespace TaskOrganizer.Domain.Calendar.Recurrence.Editing;

public sealed class ThisAndFollowingEditStrategy(IRecurrenceExpander expander, SeriesSplitter splitter) : IRecurrenceEditStrategy
{
    public RecurrenceEditScope Scope => RecurrenceEditScope.ThisAndFollowing;

    public RecurrenceEditResult Edit(CalendarEvent evt, DateTimeOffset originalStart, EventDetails details)
    {
        var split = splitter.Split(evt, originalStart, details);
        return new RecurrenceEditResult(split.Original, split.NewSeries, false, split.DiscardedOverrides);
    }

    /// <summary>Si es la primera repetición se borra la serie entera; si no, termina justo antes.</summary>
    public RecurrenceEditResult Delete(CalendarEvent evt, DateTimeOffset originalStart)
    {
        ArgumentNullException.ThrowIfNull(evt);
        evt.EnsureIsOccurrence(originalStart, expander);
        if (originalStart == evt.Start)
        {
            return new RecurrenceEditResult(evt, null, true, 0);
        }

        evt.EndBefore(originalStart, expander);
        return new RecurrenceEditResult(evt, null, false, 0);
    }

    public int PreviewDiscardedOverrides(CalendarEvent evt, DateTimeOffset originalStart, EventDetails details) =>
        splitter.CountDiscardedOverrides(evt, originalStart, details);
}
