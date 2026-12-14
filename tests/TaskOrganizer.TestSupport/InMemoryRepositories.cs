using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Application.History;
using TaskOrganizer.Application.Notes;
using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.TestSupport;

public sealed class FakeClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    public string TimeZoneId { get; set; } = "UTC";
}

/// <summary>Datos compartidos por los repositorios en memoria.</summary>
public sealed class InMemoryStore
{
    public List<Note> Notes { get; } = [];

    public List<CalendarEvent> Events { get; } = [];

    public int SaveCount { get; set; }
}

public sealed class InMemoryUnitOfWork(InMemoryStore store) : IUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        store.SaveCount++;
        return Task.CompletedTask;
    }
}

public sealed class InMemoryNoteRepository(InMemoryStore store) : INoteReader, INoteWriter
{
    private static readonly PriorityLevel[] GroupOrder =
        [PriorityLevel.Urgent, PriorityLevel.Medium, PriorityLevel.Low, PriorityLevel.None];

    public Task<Note?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(store.Notes.Find(n => n.Id == id));

    public void Add(Note note) => store.Notes.Add(note);

    public void Remove(Note note) => store.Notes.Remove(note);

    public Task<SortPosition?> GetZoneTailAsync(
        PriorityLevel priority, NoteStatus status, Guid? excludeNoteId, CancellationToken cancellationToken)
    {
        var positions = Zone(priority, status).Where(n => n.Id != excludeNoteId).Select(n => n.SortPosition).ToList();
        return Task.FromResult<SortPosition?>(positions.Count == 0 ? null : positions.Max());
    }

    public Task<IReadOnlyList<Note>> GetZoneAsync(PriorityLevel priority, NoteStatus status, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Note>>(Zone(priority, status).OrderBy(n => n.SortPosition).ToList());

    public Task<NotesBoardDto> GetBoardAsync(CancellationToken cancellationToken)
    {
        var groups = GroupOrder.Select(p => new BoardGroupDto(
            p,
            Zone(p, NoteStatus.Pending).OrderBy(n => n.SortPosition).Select(NoteDto.From).ToList(),
            Zone(p, NoteStatus.Postponed).OrderBy(n => n.SortPosition).Select(NoteDto.From).ToList()));
        return Task.FromResult(new NotesBoardDto(groups.ToList()));
    }

    public Task<HistoryPageDto> GetHistoryAsync(HistoryQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var terms = SearchTerms.Tokenize(query.Search);
        var cursor = HistoryCursor.TryDecode(query.Cursor);

        var matches = store.Notes
            .Where(n => n.Status == NoteStatus.Completed)
            .Where(n => query.Priorities is not { Count: > 0 } || query.Priorities.Contains(n.Priority))
            .Where(n => query.From is null || n.CompletedAt >= query.From)
            .Where(n => query.To is null || n.CompletedAt < query.To)
            .Where(n => Matches(n, terms))
            .Where(n => cursor is not { } c
                || n.CompletedAt < c.CompletedAt
                || (n.CompletedAt == c.CompletedAt && n.Id.CompareTo(c.Id) < 0))
            .OrderByDescending(n => n.CompletedAt).ThenByDescending(n => n.Id)
            .Take(query.PageSize + 1)
            .ToList();

        var hasMore = matches.Count > query.PageSize;
        var page = matches.Take(query.PageSize).ToList();
        var next = hasMore ? new HistoryCursor(page[^1].CompletedAt!.Value, page[^1].Id).Encode() : null;
        var groups = GroupOrder
            .Select(p => new HistoryGroupDto(p, page.Where(n => n.Priority == p).Select(NoteDto.From).ToList()))
            .Where(g => g.Items.Count > 0)
            .ToList();
        return Task.FromResult(new HistoryPageDto(groups, next));
    }

    public Task<IReadOnlyList<NoteSummaryDto>> GetSummariesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<NoteSummaryDto>>(store.Notes
            .Where(n => ids.Contains(n.Id))
            .Select(n => new NoteSummaryDto(n.Id, n.Title.Value, n.Priority, n.Status))
            .ToList());

    private static bool Matches(Note note, IReadOnlyList<string> terms)
    {
        var words = SearchTerms.Tokenize($"{note.Title.Value} {note.Description}");
        return terms.All(term => words.Any(w => w.StartsWith(term, StringComparison.Ordinal)));
    }

    private IEnumerable<Note> Zone(PriorityLevel priority, NoteStatus status) =>
        store.Notes.Where(n => n.Priority == priority && n.Status == status);
}

public sealed class InMemoryCalendarRepository(InMemoryStore store) : ICalendarEventReader, ICalendarEventWriter
{
    public Task<CalendarEvent?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(store.Events.Find(e => e.Id == id));

    public void Add(CalendarEvent calendarEvent) => store.Events.Add(calendarEvent);

    public void Remove(CalendarEvent calendarEvent) => store.Events.Remove(calendarEvent);

    public Task<IReadOnlyList<CalendarEvent>> GetLinkedToNoteAsync(Guid noteId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CalendarEvent>>(store.Events
            .Where(e => e.LinkedNoteIds.Contains(noteId)
                || e.Overrides.Any(o => o.LinkedNoteIds?.Contains(noteId) == true))
            .ToList());

    public Task<IReadOnlyList<CalendarEvent>> GetEventsForRangeAsync(DateRange range, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CalendarEvent>>(store.Events
            .Where(e => e.Start < range.End && (e.Recurrence is not null || e.End > range.Start))
            .ToList());
}
