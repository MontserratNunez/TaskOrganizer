using Microsoft.EntityFrameworkCore;
using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Infrastructure.Persistence;

namespace TaskOrganizer.Infrastructure.Repositories;

internal sealed class CalendarEventWriter(AppDbContext db) : ICalendarEventWriter
{
    public Task<CalendarEvent?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Events.Include(e => e.Overrides).FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public void Add(CalendarEvent calendarEvent) => db.Events.Add(calendarEvent);

    public void Remove(CalendarEvent calendarEvent) => db.Events.Remove(calendarEvent);

    public async Task<IReadOnlyList<CalendarEvent>> GetLinkedToNoteAsync(Guid noteId, CancellationToken cancellationToken)
    {
        // Los ids se guardan como JSON con el guid en minúsculas y entre comillas: la coincidencia es exacta.
        var pattern = $"%\"{noteId:D}\"%";
        return await db.Events
            .FromSql($"""
                SELECT * FROM CalendarEvents
                WHERE LinkedNoteIds LIKE {pattern}
                   OR Id IN (SELECT EventId FROM OccurrenceOverrides WHERE LinkedNoteIds LIKE {pattern})
                """)
            .Include(e => e.Overrides)
            .ToListAsync(cancellationToken);
    }
}
