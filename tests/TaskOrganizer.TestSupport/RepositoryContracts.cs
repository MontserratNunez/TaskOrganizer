using FluentAssertions;
using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Application.History;
using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Domain.Calendar.Recurrence;
using TaskOrganizer.Domain.Calendar.Recurrence.Editing;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.TestSupport;

/// <summary>Una "petición": repositorios y unidad de trabajo sobre el mismo almacén.</summary>
public interface IRepositoryScope : IDisposable
{
    INoteReader NoteReader { get; }

    INoteWriter NoteWriter { get; }

    ICalendarEventReader EventReader { get; }

    ICalendarEventWriter EventWriter { get; }

    IUnitOfWork UnitOfWork { get; }
}

/// <summary>Contrato de notas: lo cumplen igual la implementación EF y la de memoria.</summary>
public abstract class NoteRepositoryContract
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;

    protected abstract IRepositoryScope CreateScope();

    [Fact]
    public async Task AddedNote_IsReadBackWithAllFields()
    {
        var note = Make("Título", "Detalle", PriorityLevel.Low, 2048);
        note.Postpone(new SortPosition(5000), Now.AddHours(1));
        await SaveAsync(note);

        using var scope = CreateScope();
        var read = await scope.NoteWriter.GetAsync(note.Id, Ct);

        read.Should().NotBeNull();
        read!.Title.Value.Should().Be("Título");
        read.Description.Should().Be("Detalle");
        read.Priority.Should().Be(PriorityLevel.Low);
        read.Status.Should().Be(NoteStatus.Postponed);
        read.SortPosition.Value.Should().Be(6024);
        read.CreatedAt.Should().Be(Now);
        read.PostponedAt.Should().Be(Now.AddHours(1));
        read.CompletedAt.Should().BeNull();
    }

    [Fact]
    public async Task RemovedNote_IsGone()
    {
        var note = Make("x");
        await SaveAsync(note);
        using (var scope = CreateScope())
        {
            scope.NoteWriter.Remove((await scope.NoteWriter.GetAsync(note.Id, Ct))!);
            await scope.UnitOfWork.SaveChangesAsync(Ct);
        }

        using var check = CreateScope();
        (await check.NoteWriter.GetAsync(note.Id, Ct)).Should().BeNull();
    }

    [Fact]
    public async Task ZoneTailAndZone_RespectGroupStatusAndExclusion()
    {
        var first = Make("a", position: 1000);
        var last = Make("b", position: 3000);
        var other = Make("c", priority: PriorityLevel.Urgent, position: 9000);
        await SaveAsync(last, first, other);

        using var scope = CreateScope();
        var writer = scope.NoteWriter;
        (await writer.GetZoneTailAsync(PriorityLevel.Medium, NoteStatus.Pending, null, Ct))!.Value.Value.Should().Be(3000);
        (await writer.GetZoneTailAsync(PriorityLevel.Medium, NoteStatus.Pending, last.Id, Ct))!.Value.Value.Should().Be(1000);
        (await writer.GetZoneTailAsync(PriorityLevel.Medium, NoteStatus.Postponed, null, Ct)).Should().BeNull();
        (await writer.GetZoneAsync(PriorityLevel.Medium, NoteStatus.Pending, Ct)).Select(n => n.Id)
            .Should().Equal(first.Id, last.Id);
    }

    [Fact]
    public async Task Board_HasFourOrderedGroups_WithoutCompleted()
    {
        var active = Make("activa", position: 2000);
        var activeFirst = Make("primera", position: 1000);
        var postponed = Make("pospuesta", position: 10);
        postponed.Postpone(null, Now);
        var done = Make("hecha");
        done.Complete(Now);
        await SaveAsync(active, activeFirst, postponed, done);

        using var scope = CreateScope();
        var board = await scope.NoteReader.GetBoardAsync(Ct);

        board.Groups.Select(g => g.Priority).Should().Equal(
            PriorityLevel.Urgent, PriorityLevel.Medium, PriorityLevel.Low, PriorityLevel.None);
        var medium = board.Groups[1];
        medium.Active.Select(n => n.Title).Should().Equal("primera", "activa");
        medium.Postponed.Select(n => n.Title).Should().Equal("pospuesta");
    }

    [Fact]
    public async Task History_FiltersByPriorityAndDate_NewestFirst()
    {
        await SaveAsync(
            Done("vieja", PriorityLevel.Medium, Now.AddDays(-10)),
            Done("reciente", PriorityLevel.Medium, Now.AddDays(-1)),
            Done("urgente", PriorityLevel.Urgent, Now.AddDays(-2)),
            Make("pendiente"));

        using var scope = CreateScope();
        var all = await scope.NoteReader.GetHistoryAsync(new HistoryQuery(), Ct);
        all.Groups.Select(g => g.Priority).Should().Equal(PriorityLevel.Urgent, PriorityLevel.Medium);
        all.Groups[1].Items.Select(n => n.Title).Should().Equal("reciente", "vieja");
        all.NextCursor.Should().BeNull();

        var filtered = await scope.NoteReader.GetHistoryAsync(
            new HistoryQuery([PriorityLevel.Medium], From: Now.AddDays(-5), To: Now), Ct);
        filtered.Groups.SelectMany(g => g.Items).Select(n => n.Title).Should().Equal("reciente");
    }

    [Fact]
    public async Task History_PagesByCursor_WithoutSkippingOrRepeating()
    {
        // Dos pares con la misma fecha de completado obligan a desempatar por Id.
        var notes = new[] { 1, 1, 2, 2, 3 }.Select((day, i) => Done($"n{i}", PriorityLevel.Low, Now.AddDays(-day))).ToArray();
        await SaveAsync(notes);

        using var scope = CreateScope();
        var seen = new List<Guid>();
        string? cursor = null;
        var pages = 0;
        do
        {
            var page = await scope.NoteReader.GetHistoryAsync(new HistoryQuery(Cursor: cursor, PageSize: 2), Ct);
            seen.AddRange(page.Groups.SelectMany(g => g.Items).Select(n => n.Id));
            cursor = page.NextCursor;
            pages++;
        }
        while (cursor is not null);

        pages.Should().Be(3);
        seen.Should().OnlyHaveUniqueItems().And.BeEquivalentTo(notes.Select(n => n.Id));
    }

    [Theory]
    [InlineData("informacion")]
    [InlineData("INFORMACIÓN")]
    [InlineData("inform")]
    [InlineData("anual presupuesto")]
    public async Task History_Search_IgnoresCaseAndAccents_InTitleAndDescription(string search)
    {
        var match = Done("Información anual", PriorityLevel.Low, Now, "Revisar el presupuesto");
        await SaveAsync(match, Done("Otra cosa", PriorityLevel.Low, Now));

        using var scope = CreateScope();
        var page = await scope.NoteReader.GetHistoryAsync(new HistoryQuery(Search: search), Ct);

        page.Groups.SelectMany(g => g.Items).Select(n => n.Id).Should().Equal(match.Id);
    }

    [Fact]
    public async Task History_Search_FollowsRenamesAndDeletes_AndToleratesSymbols()
    {
        var renamed = Done("alfa", PriorityLevel.Low, Now);
        var removed = Done("gamma", PriorityLevel.Low, Now);
        await SaveAsync(renamed, removed);
        using (var scope = CreateScope())
        {
            (await scope.NoteWriter.GetAsync(renamed.Id, Ct))!.Rename(NoteTitle.Create("beta"), Now);
            scope.NoteWriter.Remove((await scope.NoteWriter.GetAsync(removed.Id, Ct))!);
            await scope.UnitOfWork.SaveChangesAsync(Ct);
        }

        using var check = CreateScope();
        async Task<int> CountAsync(string search) =>
            (await check.NoteReader.GetHistoryAsync(new HistoryQuery(Search: search), Ct)).Groups.Sum(g => g.Items.Count);

        (await CountAsync("alfa")).Should().Be(0);
        (await CountAsync("beta")).Should().Be(1);
        (await CountAsync("gamma")).Should().Be(0);
        (await CountAsync("\"beta\" (*")).Should().Be(1);
    }

    [Fact]
    public async Task Summaries_ReturnOnlyExistingNotes()
    {
        var note = Make("x");
        await SaveAsync(note);

        using var scope = CreateScope();
        var summaries = await scope.NoteReader.GetSummariesAsync([note.Id, Guid.NewGuid()], Ct);

        summaries.Should().ContainSingle().Which.Title.Should().Be("x");
    }

    private static Note Make(
        string title, string? description = null, PriorityLevel priority = PriorityLevel.Medium, long position = 1024)
    {
        var note = Note.Create(NoteTitle.Create(title), description, priority, null, Now);
        note.Reposition(new SortPosition(position), Now);
        return note;
    }

    private static Note Done(string title, PriorityLevel priority, DateTimeOffset completedAt, string? description = null)
    {
        var note = Make(title, description, priority);
        note.Complete(completedAt);
        return note;
    }

    private async Task SaveAsync(params Note[] notes)
    {
        using var scope = CreateScope();
        foreach (var note in notes)
        {
            scope.NoteWriter.Add(note);
        }

        await scope.UnitOfWork.SaveChangesAsync(Ct);
    }
}

/// <summary>Contrato de eventos de calendario.</summary>
public abstract class CalendarRepositoryContract
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly RecurrenceExpander Expander = new();
    private static readonly DateTimeOffset Start = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateRange Week = new(Start.AddHours(-10), Start.AddHours(-10).AddDays(7));

    protected abstract IRepositoryScope CreateScope();

    [Fact]
    public async Task SingleEvent_RoundTripsWithoutRecurrence()
    {
        var evt = CalendarEvent.Create(Details(Start, null, "Único"));
        await SaveAsync(evt);

        var read = await ReadAsync(evt.Id);

        read!.Recurrence.Should().BeNull();
        read.Title.Should().Be("Único");
        read.Start.Should().Be(Start);
        read.End.Should().Be(Start.AddHours(1));
        read.TimeZoneId.Should().Be("UTC");
    }

    [Fact]
    public async Task Series_RoundTripsRuleNotesAndOverrides()
    {
        var (seriesNote, occurrenceNote) = (Guid.NewGuid(), Guid.NewGuid());
        var rule = new RecurrenceRule(RecurrenceFrequency.Weekly, 1, WeekDays.Monday | WeekDays.Wednesday, count: 20);
        var evt = CalendarEvent.Create(Details(Start, rule, notes: [seriesNote]));
        var wednesday = Start.AddDays(2);
        evt.EditOccurrence(wednesday, Details(wednesday.AddHours(2), rule, "Movida", [occurrenceNote]), Expander);
        evt.CancelOccurrence(Start, Expander);
        await SaveAsync(evt);

        var read = await ReadAsync(evt.Id);

        read!.Recurrence.Should().Be(rule);
        read.LinkedNoteIds.Should().Equal(seriesNote);
        read.Overrides.Should().HaveCount(2);
        var occurrence = read.GetOccurrences(Week, Expander).Should().ContainSingle().Subject;
        occurrence.Title.Should().Be("Movida");
        occurrence.Start.Should().Be(wednesday.AddHours(2));
        occurrence.LinkedNoteIds.Should().Equal(occurrenceNote);
    }

    [Fact]
    public async Task Overrides_CanBeUpdatedAndRestored()
    {
        var evt = CalendarEvent.Create(Details(Start, Daily()));
        var day = Start.AddDays(1);
        evt.EditOccurrence(day, Details(day, Daily(), "Primera"), Expander);
        await SaveAsync(evt);

        await ChangeAsync(evt.Id, e => e.EditOccurrence(day, Details(day, Daily(), "Segunda"), Expander));
        (await ReadAsync(evt.Id))!.Overrides.Should().ContainSingle().Which.Title.Should().Be("Segunda");

        await ChangeAsync(evt.Id, e => e.CancelOccurrence(day, Expander));
        (await ReadAsync(evt.Id))!.Overrides.Should().ContainSingle().Which.IsCancelled.Should().BeTrue();

        await ChangeAsync(evt.Id, e => e.RestoreOccurrence(day));
        (await ReadAsync(evt.Id))!.Overrides.Should().BeEmpty();
    }

    [Fact]
    public async Task Split_PersistsTrimmedSeriesAndNewSeriesWithItsOverrides()
    {
        var evt = CalendarEvent.Create(Details(Start, Daily()));
        evt.CancelOccurrence(Start.AddDays(1), Expander);
        evt.CancelOccurrence(Start.AddDays(5), Expander);
        await SaveAsync(evt);
        var cut = Start.AddDays(3);
        Guid createdId;

        using (var scope = CreateScope())
        {
            var original = await scope.EventWriter.GetAsync(evt.Id, Ct);
            var result = new SeriesSplitter(Expander).Split(original!, cut, Details(cut, Daily(), "Nueva"));
            scope.EventWriter.Add(result.NewSeries!);
            createdId = result.NewSeries!.Id;
            await scope.UnitOfWork.SaveChangesAsync(Ct);
        }

        var trimmed = await ReadAsync(evt.Id);
        trimmed!.Recurrence!.Until.Should().Be(cut.AddTicks(-1));
        trimmed.Overrides.Should().ContainSingle().Which.OriginalStart.Should().Be(Start.AddDays(1));
        var created = await ReadAsync(createdId);
        created!.Title.Should().Be("Nueva");
        created.Overrides.Should().ContainSingle().Which.OriginalStart.Should().Be(Start.AddDays(5));
    }

    [Fact]
    public async Task RangeQuery_ReturnsOverlappingSingleEventsAndStartedSeries()
    {
        var inside = CalendarEvent.Create(Details(Start, null, "dentro"));
        var past = CalendarEvent.Create(Details(Start.AddDays(-30), null, "pasado"));
        var future = CalendarEvent.Create(Details(Start.AddDays(30), Daily(), "futura"));
        var series = CalendarEvent.Create(Details(Start.AddDays(-30), Daily(), "serie"));
        series.CancelOccurrence(Start, Expander);
        await SaveAsync(inside, past, future, series);

        using var scope = CreateScope();
        var events = await scope.EventReader.GetEventsForRangeAsync(Week, Ct);

        events.Select(e => e.Title).Should().BeEquivalentTo("dentro", "serie");
        events.Single(e => e.Title == "serie").Overrides.Should().ContainSingle();
    }

    [Fact]
    public async Task LinkedToNote_FindsSeriesAndOverrideLinks_AndUnlinkPersists()
    {
        var note = Guid.NewGuid();
        var bySeries = CalendarEvent.Create(Details(Start, null, "serie", [note]));
        var byOverride = CalendarEvent.Create(Details(Start, Daily(), "excepción"));
        byOverride.EditOccurrence(Start.AddDays(1), Details(Start.AddDays(1), Daily(), "excepción", [note]), Expander);
        var unrelated = CalendarEvent.Create(Details(Start, null, "otro", [Guid.NewGuid()]));
        await SaveAsync(bySeries, byOverride, unrelated);

        using (var scope = CreateScope())
        {
            var linked = await scope.EventWriter.GetLinkedToNoteAsync(note, Ct);
            linked.Select(e => e.Id).Should().BeEquivalentTo([bySeries.Id, byOverride.Id]);
            foreach (var evt in linked)
            {
                evt.UnlinkNote(note);
            }

            await scope.UnitOfWork.SaveChangesAsync(Ct);
        }

        using var check = CreateScope();
        (await check.EventWriter.GetLinkedToNoteAsync(note, Ct)).Should().BeEmpty();
        (await ReadAsync(bySeries.Id))!.LinkedNoteIds.Should().BeEmpty();
    }

    [Fact]
    public async Task RemovedSeries_IsGone()
    {
        var evt = CalendarEvent.Create(Details(Start, Daily()));
        evt.CancelOccurrence(Start, Expander);
        await SaveAsync(evt);

        using (var scope = CreateScope())
        {
            scope.EventWriter.Remove((await scope.EventWriter.GetAsync(evt.Id, Ct))!);
            await scope.UnitOfWork.SaveChangesAsync(Ct);
        }

        (await ReadAsync(evt.Id)).Should().BeNull();
    }

    private static RecurrenceRule Daily() => new(RecurrenceFrequency.Daily);

    private static EventDetails Details(
        DateTimeOffset start, RecurrenceRule? rule, string title = "Reunión", IReadOnlyCollection<Guid>? notes = null) =>
        new(title, null, start, start.AddHours(1), false, rule, "UTC", notes);

    private async Task SaveAsync(params CalendarEvent[] events)
    {
        using var scope = CreateScope();
        foreach (var evt in events)
        {
            scope.EventWriter.Add(evt);
        }

        await scope.UnitOfWork.SaveChangesAsync(Ct);
    }

    private async Task ChangeAsync(Guid id, Action<CalendarEvent> change)
    {
        using var scope = CreateScope();
        change((await scope.EventWriter.GetAsync(id, Ct))!);
        await scope.UnitOfWork.SaveChangesAsync(Ct);
    }

    private async Task<CalendarEvent?> ReadAsync(Guid id)
    {
        using var scope = CreateScope();
        return await scope.EventWriter.GetAsync(id, Ct);
    }
}
