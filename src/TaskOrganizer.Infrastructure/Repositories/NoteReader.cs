using Microsoft.EntityFrameworkCore;
using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Application.History;
using TaskOrganizer.Application.Notes;
using TaskOrganizer.Domain.Notes;
using TaskOrganizer.Infrastructure.Persistence;

namespace TaskOrganizer.Infrastructure.Repositories;

internal sealed class NoteReader(AppDbContext db) : INoteReader
{
    private static readonly PriorityLevel[] GroupOrder =
        [PriorityLevel.Urgent, PriorityLevel.Medium, PriorityLevel.Low, PriorityLevel.None];

    public async Task<NotesBoardDto> GetBoardAsync(CancellationToken cancellationToken)
    {
        var notes = await db.Notes.AsNoTracking()
            .Where(n => n.Status != NoteStatus.Completed)
            .OrderBy(n => n.Priority).ThenBy(n => n.Status).ThenBy(n => n.SortPosition)
            .ToListAsync(cancellationToken);

        var groups = GroupOrder.Select(priority => new BoardGroupDto(
            priority,
            notes.Where(n => n.Priority == priority && n.Status == NoteStatus.Pending).Select(NoteDto.From).ToList(),
            notes.Where(n => n.Priority == priority && n.Status == NoteStatus.Postponed).Select(NoteDto.From).ToList()));
        return new NotesBoardDto(groups.ToList());
    }

    public async Task<HistoryPageDto> GetHistoryAsync(HistoryQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        // La búsqueda de texto usa la tabla FTS5 (sin tildes ni mayúsculas), no LIKE '%...%'.
        var match = SearchTerms.ToFtsMatch(query.Search);
        IQueryable<Note> source = match is null
            ? db.Notes
            : db.Notes.FromSql($"SELECT * FROM Notes WHERE Id IN (SELECT NoteId FROM NotesFts WHERE NotesFts MATCH {match})");

        var notes = source.AsNoTracking().Where(n => n.Status == NoteStatus.Completed);
        if (query.Priorities is { Count: > 0 } priorities)
        {
            var wanted = priorities.ToList();
            notes = notes.Where(n => wanted.Contains(n.Priority));
        }

        if (query.From is { } from)
        {
            notes = notes.Where(n => n.CompletedAt >= from);
        }

        if (query.To is { } to)
        {
            notes = notes.Where(n => n.CompletedAt < to);
        }

        if (HistoryCursor.TryDecode(query.Cursor) is { } cursor)
        {
            var (at, id) = (cursor.CompletedAt, cursor.Id);
            notes = notes.Where(n => n.CompletedAt < at || (n.CompletedAt == at && n.Id.CompareTo(id) < 0));
        }

        var page = await notes
            .OrderByDescending(n => n.CompletedAt).ThenByDescending(n => n.Id)
            .Take(query.PageSize + 1)
            .ToListAsync(cancellationToken);

        var hasMore = page.Count > query.PageSize;
        if (hasMore)
        {
            page.RemoveAt(page.Count - 1);
        }

        var nextCursor = hasMore ? new HistoryCursor(page[^1].CompletedAt!.Value, page[^1].Id).Encode() : null;
        var groups = GroupOrder
            .Select(priority => new HistoryGroupDto(
                priority, page.Where(n => n.Priority == priority).Select(NoteDto.From).ToList()))
            .Where(g => g.Items.Count > 0)
            .ToList();
        return new HistoryPageDto(groups, nextCursor);
    }

    public async Task<IReadOnlyList<NoteSummaryDto>> GetSummariesAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ids);
        if (ids.Count == 0)
        {
            return [];
        }

        var wanted = ids.ToList();
        var rows = await db.Notes.AsNoTracking()
            .Where(n => wanted.Contains(n.Id))
            .Select(n => new { n.Id, n.Title, n.Priority, n.Status })
            .ToListAsync(cancellationToken);
        return rows.Select(n => new NoteSummaryDto(n.Id, n.Title.Value, n.Priority, n.Status)).ToList();
    }
}
