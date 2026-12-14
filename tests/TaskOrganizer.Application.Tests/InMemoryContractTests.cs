using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.TestSupport;

namespace TaskOrganizer.Application.Tests;

internal sealed class InMemoryScope(InMemoryStore store) : IRepositoryScope
{
    private readonly InMemoryNoteRepository _notes = new(store);
    private readonly InMemoryCalendarRepository _events = new(store);

    public INoteReader NoteReader => _notes;

    public INoteWriter NoteWriter => _notes;

    public ICalendarEventReader EventReader => _events;

    public ICalendarEventWriter EventWriter => _events;

    public IUnitOfWork UnitOfWork { get; } = new InMemoryUnitOfWork(store);

    public void Dispose()
    {
    }
}

public sealed class InMemoryNoteRepositoryContractTests : NoteRepositoryContract
{
    private readonly InMemoryStore _store = new();

    protected override IRepositoryScope CreateScope() => new InMemoryScope(_store);
}

public sealed class InMemoryCalendarRepositoryContractTests : CalendarRepositoryContract
{
    private readonly InMemoryStore _store = new();

    protected override IRepositoryScope CreateScope() => new InMemoryScope(_store);
}
