using TaskOrganizer.Domain.Calendar;

namespace TaskOrganizer.Application.Abstractions;

public interface ICalendarEventWriter
{
    /// <summary>Evento con sus excepciones, para modificarlo.</summary>
    Task<CalendarEvent?> GetAsync(Guid id, CancellationToken cancellationToken);

    void Add(CalendarEvent calendarEvent);

    /// <summary>Borra el evento y sus excepciones.</summary>
    void Remove(CalendarEvent calendarEvent);

    /// <summary>Eventos (con excepciones) que enlazan la nota en la serie o en alguna excepción.</summary>
    Task<IReadOnlyList<CalendarEvent>> GetLinkedToNoteAsync(Guid noteId, CancellationToken cancellationToken);
}
