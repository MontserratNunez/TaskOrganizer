using FluentAssertions;
using FluentValidation;
using TaskOrganizer.Application.Calendar;
using TaskOrganizer.Application.Common;
using TaskOrganizer.Application.History;
using TaskOrganizer.Application.Notes;
using TaskOrganizer.Domain.Common;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Application.Tests;

public sealed class NoteUseCaseTests : IDisposable
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private Task<NoteDto> CreateAsync(string title, PriorityLevel priority = PriorityLevel.Medium) =>
        _app.Get<CreateNoteHandler>().HandleAsync(new CreateNoteCommand(title, null, priority), Ct);

    private async Task<BoardGroupDto> GroupAsync(PriorityLevel priority) =>
        (await _app.Get<GetNotesBoardHandler>().HandleAsync(Ct)).Groups.Single(g => g.Priority == priority);

    [Fact]
    public async Task Create_AppendsAtEndOfGroup()
    {
        await CreateAsync("a");
        await CreateAsync("b");

        (await GroupAsync(PriorityLevel.Medium)).Active.Select(n => n.Title).Should().Equal("a", "b");
        _app.Store.SaveCount.Should().Be(2);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_InvalidTitle_FailsValidation_AndSavesNothing(string title)
    {
        await FluentActions.Awaiting(() => CreateAsync(title)).Should().ThrowAsync<ValidationException>();
        _app.Store.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Update_ChangingPriority_MovesToEndOfTargetGroup()
    {
        await CreateAsync("urgente", PriorityLevel.Urgent);
        var note = await CreateAsync("media");

        await _app.Get<UpdateNoteHandler>()
            .HandleAsync(new UpdateNoteCommand(note.Id, "renombrada", "d", PriorityLevel.Urgent), Ct);

        var urgent = await GroupAsync(PriorityLevel.Urgent);
        urgent.Active.Select(n => n.Title).Should().Equal("urgente", "renombrada");
        urgent.Active[1].Description.Should().Be("d");
    }

    [Fact]
    public async Task Move_ReordersAndChangesGroup()
    {
        var a = await CreateAsync("a");
        var b = await CreateAsync("b");
        var c = await CreateAsync("c", PriorityLevel.Low);

        await _app.Get<MoveNoteHandler>().HandleAsync(new MoveNoteCommand(c.Id, PriorityLevel.Medium, a.Id, b.Id), Ct);

        (await GroupAsync(PriorityLevel.Medium)).Active.Select(n => n.Title).Should().Equal("a", "c", "b");
        (await GroupAsync(PriorityLevel.Low)).Active.Should().BeEmpty();
    }

    [Fact]
    public async Task Move_WithoutGap_RebalancesZone()
    {
        var a = await CreateAsync("a");
        var b = await CreateAsync("b");
        var c = await CreateAsync("c");
        _app.Store.Notes.Single(n => n.Id == a.Id).Reposition(new SortPosition(10), _app.Clock.UtcNow);
        _app.Store.Notes.Single(n => n.Id == b.Id).Reposition(new SortPosition(11), _app.Clock.UtcNow);

        await _app.Get<MoveNoteHandler>().HandleAsync(new MoveNoteCommand(c.Id, PriorityLevel.Medium, a.Id, b.Id), Ct);

        var active = (await GroupAsync(PriorityLevel.Medium)).Active;
        active.Select(n => n.Title).Should().Equal("a", "c", "b");
        active.Select(n => n.SortPosition).Should().Equal(1024, 1536, 2048);
    }

    [Fact]
    public async Task Move_UnknownNeighbour_Throws()
    {
        var a = await CreateAsync("a");
        await FluentActions
            .Awaiting(() => _app.Get<MoveNoteHandler>()
                .HandleAsync(new MoveNoteCommand(a.Id, PriorityLevel.Medium, Guid.NewGuid(), null), Ct))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task PostponeAndResume_KeepZoneOrder()
    {
        var a = await CreateAsync("a");
        await CreateAsync("b");

        await _app.Get<PostponeNoteHandler>().HandleAsync(new PostponeNoteCommand(a.Id), Ct);
        (await GroupAsync(PriorityLevel.Medium)).Postponed.Select(n => n.Title).Should().Equal("a");

        await _app.Get<ResumeNoteHandler>().HandleAsync(new ResumeNoteCommand(a.Id), Ct);
        (await GroupAsync(PriorityLevel.Medium)).Active.Select(n => n.Title).Should().Equal("b", "a");
    }

    [Fact]
    public async Task CompleteAndReopen_MovesThroughHistory()
    {
        var a = await CreateAsync("a");
        await CreateAsync("b");
        await _app.Get<CompleteNoteHandler>().HandleAsync(new CompleteNoteCommand(a.Id), Ct);

        var history = await _app.Get<GetHistoryHandler>().HandleAsync(new HistoryQuery(), Ct);
        history.Groups.Single().Items.Single().Title.Should().Be("a");

        await _app.Get<ReopenNoteHandler>().HandleAsync(new ReopenNoteCommand(a.Id), Ct);
        (await GroupAsync(PriorityLevel.Medium)).Active.Select(n => n.Title).Should().Equal("b", "a");
    }

    [Fact]
    public async Task History_InvalidQuery_FailsValidation()
    {
        var handler = _app.Get<GetHistoryHandler>();
        await FluentActions.Awaiting(() => handler.HandleAsync(new HistoryQuery(PageSize: 0), Ct))
            .Should().ThrowAsync<ValidationException>();
        await FluentActions
            .Awaiting(() => handler.HandleAsync(
                new HistoryQuery(From: _app.Clock.UtcNow, To: _app.Clock.UtcNow.AddDays(-1)), Ct))
            .Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task Delete_RemovesNote_AndUnlinksItFromEvents()
    {
        var note = await CreateAsync("a");
        var start = _app.Clock.UtcNow;
        await _app.Get<CreateEventHandler>().HandleAsync(
            new CreateEventCommand(new EventInput("e", null, start, start.AddHours(1), false, null, [note.Id])), Ct);

        await _app.Get<DeleteNoteHandler>().HandleAsync(new DeleteNoteCommand(note.Id), Ct);

        _app.Store.Notes.Should().BeEmpty();
        _app.Store.Events.Single().LinkedNoteIds.Should().BeEmpty();
    }

    [Fact]
    public async Task DeletePermanently_OnlyAllowsCompletedNotes()
    {
        var note = await CreateAsync("a");
        var handler = _app.Get<DeleteNotePermanentlyHandler>();

        await FluentActions.Awaiting(() => handler.HandleAsync(new DeleteNotePermanentlyCommand(note.Id), Ct))
            .Should().ThrowAsync<DomainException>();

        await _app.Get<CompleteNoteHandler>().HandleAsync(new CompleteNoteCommand(note.Id), Ct);
        await handler.HandleAsync(new DeleteNotePermanentlyCommand(note.Id), Ct);
        _app.Store.Notes.Should().BeEmpty();
    }
}
