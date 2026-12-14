using TaskOrganizer.Domain.Calendar;

namespace TaskOrganizer.Application.Abstractions;

public interface ICalendarEventReader
{
    /// <summary>
    /// Eventos que pueden tener repeticiones en el rango: únicos que solapan con él y series que
    /// empiezan antes de su fin, con sus excepciones. Sin seguimiento de cambios.
    /// </summary>
    Task<IReadOnlyList<CalendarEvent>> GetEventsForRangeAsync(DateRange range, CancellationToken cancellationToken);
}
