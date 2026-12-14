using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Application.Common;

public static class RepositoryExtensions
{
    public static async Task<Note> GetRequiredAsync(this INoteWriter notes, Guid id, CancellationToken cancellationToken) =>
        await notes.GetAsync(id, cancellationToken) ?? throw new NotFoundException("Nota", id);

    public static async Task<CalendarEvent> GetRequiredAsync(
        this ICalendarEventWriter events, Guid id, CancellationToken cancellationToken) =>
        await events.GetAsync(id, cancellationToken) ?? throw new NotFoundException("Evento", id);
}
