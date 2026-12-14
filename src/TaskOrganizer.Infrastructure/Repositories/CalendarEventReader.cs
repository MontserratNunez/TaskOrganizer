using Microsoft.EntityFrameworkCore;
using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Infrastructure.Persistence;

namespace TaskOrganizer.Infrastructure.Repositories;

internal sealed class CalendarEventReader(AppDbContext db) : ICalendarEventReader
{
    public async Task<IReadOnlyList<CalendarEvent>> GetEventsForRangeAsync(DateRange range, CancellationToken cancellationToken)
    {
        var (from, to) = (range.Start, range.End);

        // Una sola consulta: únicos que solapan con el rango + todas las series que empiezan antes de su fin.
        // La expansión de repeticiones y excepciones se hace en memoria.
        return await db.Events.AsNoTracking()
            .Include(e => e.Overrides)
            .Where(e => e.Start < to && (e.Recurrence != null || e.End > from))
            .ToListAsync(cancellationToken);
    }
}
