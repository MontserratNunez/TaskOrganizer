using TaskOrganizer.Domain.Common;

namespace TaskOrganizer.Domain.Calendar.Recurrence.Editing;

/// <param name="Original">Serie original (modificada).</param>
/// <param name="NewSeries">Serie nueva; null si la repetición era la primera y se editó la serie entera.</param>
/// <param name="DiscardedOverrides">Excepciones posteriores al corte que se descartaron.</param>
public sealed record SplitResult(CalendarEvent Original, CalendarEvent? NewSeries, int DiscardedOverrides);

/// <summary>Divide una serie en el punto de corte para editar "Este y los siguientes".</summary>
public sealed class SeriesSplitter(IRecurrenceExpander expander)
{
    public SplitResult Split(CalendarEvent original, DateTimeOffset cut, EventDetails details)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(details);
        var rule = RequireRecurring(original);
        original.EnsureIsOccurrence(cut, expander);

        // Primera repetición: no se divide, es "Toda la serie".
        if (cut == original.Start)
        {
            return new SplitResult(original, null, original.EditSeries(details));
        }

        var zone = TimeZoneInfo.FindSystemTimeZoneById(original.TimeZoneId);
        var before = expander.CountBefore(original.Start, rule, zone, cut);
        var unchanged = IsScheduleUnchanged(original, cut, details);
        var following = original.Overrides.Where(o => o.OriginalStart > cut).ToList();

        // Con Count, la serie nueva conserva las repeticiones que le quedaban.
        var newRule = details.Recurrence;
        if (newRule == rule && rule.Count is { } total)
        {
            newRule = rule.WithEnd(null, total - before);
        }

        var created = CalendarEvent.Create(details with { Recurrence = newRule });
        original.EndBefore(cut, expander);

        var discarded = 0;
        if (unchanged)
        {
            foreach (var ov in following)
            {
                created.ImportOverride(ov);
            }
        }
        else
        {
            discarded = following.Count;
        }

        return new SplitResult(original, created, discarded);
    }

    public int CountDiscardedOverrides(CalendarEvent original, DateTimeOffset cut, EventDetails details)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(details);
        RequireRecurring(original);
        original.EnsureIsOccurrence(cut, expander);

        if (cut == original.Start)
        {
            return original.CountOverridesDiscardedByEditSeries(details);
        }

        return IsScheduleUnchanged(original, cut, details)
            ? 0
            : original.Overrides.Count(o => o.OriginalStart > cut);
    }

    private static RecurrenceRule RequireRecurring(CalendarEvent evt) =>
        evt.Recurrence ?? throw new InvalidRecurrenceException("El evento no es recurrente.");

    private static bool IsScheduleUnchanged(CalendarEvent original, DateTimeOffset cut, EventDetails details) =>
        details.Start == cut
        && details.End - details.Start == original.Duration
        && details.IsAllDay == original.IsAllDay
        && details.TimeZoneId == original.TimeZoneId
        && details.Recurrence == original.Recurrence;
}
