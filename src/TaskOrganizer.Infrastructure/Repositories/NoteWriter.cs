using Microsoft.EntityFrameworkCore;
using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Domain.Notes;
using TaskOrganizer.Infrastructure.Persistence;

namespace TaskOrganizer.Infrastructure.Repositories;

internal sealed class NoteWriter(AppDbContext db) : INoteWriter
{
    public Task<Note?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Notes.FirstOrDefaultAsync(n => n.Id == id, cancellationToken);

    public void Add(Note note) => db.Notes.Add(note);

    public void Remove(Note note) => db.Notes.Remove(note);

    public async Task<SortPosition?> GetZoneTailAsync(
        PriorityLevel priority, NoteStatus status, Guid? excludeNoteId, CancellationToken cancellationToken)
    {
        var query = db.Notes.AsNoTracking().Where(n => n.Priority == priority && n.Status == status);
        if (excludeNoteId is { } excluded)
        {
            query = query.Where(n => n.Id != excluded);
        }

        var tail = await query
            .OrderByDescending(n => n.SortPosition)
            .Select(n => n.SortPosition)
            .Take(1)
            .ToListAsync(cancellationToken);
        return tail.Count == 0 ? null : tail[0];
    }

    public async Task<IReadOnlyList<Note>> GetZoneAsync(
        PriorityLevel priority, NoteStatus status, CancellationToken cancellationToken) =>
        await db.Notes
            .Where(n => n.Priority == priority && n.Status == status)
            .OrderBy(n => n.SortPosition)
            .ToListAsync(cancellationToken);
}
