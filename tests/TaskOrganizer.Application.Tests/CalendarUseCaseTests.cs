using FluentAssertions;
using FluentValidation;
using TaskOrganizer.Application.Calendar;
using TaskOrganizer.Application.Common;
using TaskOrganizer.Application.Notes;
using TaskOrganizer.Domain.Calendar.Recurrence;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Application.Tests;

public sealed class CalendarUseCaseTests : IDisposable
{
    private static readonly CancellationToken Ct = CancellationToken.None;
    private static readonly DateTimeOffset Start = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Monday = new(2026, 12, 14);
    private static readonly RecurrenceDto Daily = new(RecurrenceFrequency.Daily);
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static EventInput Input(
        DateTimeOffset start,
        RecurrenceDto? recurrence = null,
        string title = "Reunión",
        IReadOnlyCollection<Guid>? notes = null) =>
        new(title, null, start, start.AddHours(1), false, recurrence, notes);

    private Task<EventDto> CreateAsync(EventInput input) =>
        _app.Get<CreateEventHandler>().HandleAsync(new CreateEventCommand(input), Ct);

    private Task<WeekViewDto> WeekAsync(DateOnly? week = null) =>
        _app.Get<GetWeekViewHandler>().HandleAsync(new GetWeekViewQuery(week ?? Monday), Ct);

    [Fact]
    public async Task Create_Invalid_FailsValidation()
    {
        var bad = Input(Start) with { End = Start };
        await FluentActions.Awaiting(() => CreateAsync(bad)).Should().ThrowAsync<ValidationException>();

        var badRule = Input(Start, Daily with { Count = 2, Until = Start.AddDays(3) });
        await FluentActions.Awaiting(() => CreateAsync(badRule)).Should().ThrowAsync<ValidationException>();
        _app.Store.Events.Should().BeEmpty();
    }

    [Fact]
    public async Task Create_WithUnknownNote_Throws() =>
        await FluentActions.Awaiting(() => CreateAsync(Input(Start, notes: [Guid.NewGuid()])))
            .Should().ThrowAsync<NotFoundException>();

    [Fact]
    public async Task Week_ExpandsSeries_AndIncludesNoteSummaries()
    {
        var note = await _app.Get<CreateNoteHandler>()
            .HandleAsync(new CreateNoteCommand("preparar", null, PriorityLevel.Urgent), Ct);
        await CreateAsync(Input(Start, Daily, notes: [note.Id]));

        var view = await WeekAsync();

        view.Occurrences.Should().HaveCount(7).And.OnlyContain(o => o.IsRecurring);
        view.Notes.Should().ContainSingle().Which.Title.Should().Be("preparar");
    }

    [Fact]
    public async Task Week_UsesLocalMidnightOfClockTimeZone()
    {
        _app.Clock.TimeZoneId = "Europe/Madrid";

        // Lunes 00:30 en Madrid (+01:00) es domingo 23:30 UTC: pertenece a la semana que empieza el lunes.
        var lateSunday = new DateTimeOffset(2026, 12, 13, 23, 30, 0, TimeSpan.Zero);
        await CreateAsync(Input(lateSunday));

        (await WeekAsync()).Occurrences.Should().ContainSingle();
        (await WeekAsync(Monday.AddDays(-7))).Occurrences.Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateAndRestoreOccurrence_AffectOnlyThatDay()
    {
        var evt = await CreateAsync(Input(Start, Daily));
        var day = Start.AddDays(2);

        var updated = await _app.Get<UpdateOccurrenceHandler>().HandleAsync(
            new UpdateOccurrenceCommand(evt.Id, day, "Solo hoy", null, day.AddHours(3), null, null), Ct);

        updated.Title.Should().Be("Solo hoy");
        updated.End.Should().Be(day.AddHours(4));
        updated.IsModified.Should().BeTrue();
        (await WeekAsync()).Occurrences.Count(o => o.Title == "Reunión").Should().Be(6);

        var restored = await _app.Get<RestoreOccurrenceHandler>()
            .HandleAsync(new RestoreOccurrenceCommand(evt.Id, day), Ct);
        restored.IsModified.Should().BeFalse();
        restored.Start.Should().Be(day);
    }

    [Fact]
    public async Task CancelOccurrence_HidesIt_AndCanBeRestored()
    {
        var evt = await CreateAsync(Input(Start, Daily));
        var day = Start.AddDays(1);

        await _app.Get<CancelOccurrenceHandler>().HandleAsync(new CancelOccurrenceCommand(evt.Id, day), Ct);
        (await WeekAsync()).Occurrences.Should().HaveCount(6);

        await _app.Get<RestoreOccurrenceHandler>().HandleAsync(new RestoreOccurrenceCommand(evt.Id, day), Ct);
        (await WeekAsync()).Occurrences.Should().HaveCount(7);
    }

    [Fact]
    public async Task UpdateFromOccurrence_SplitsSeriesInASingleSave()
    {
        var evt = await CreateAsync(Input(Start, Daily));
        var saves = _app.Store.SaveCount;
        var cut = Start.AddDays(3);

        var created = await _app.Get<UpdateFromOccurrenceHandler>()
            .HandleAsync(new UpdateFromOccurrenceCommand(evt.Id, cut, Input(cut, Daily, "Nueva")), Ct);

        created.Id.Should().NotBe(evt.Id);
        _app.Store.SaveCount.Should().Be(saves + 1);
        (await WeekAsync()).Occurrences.Select(o => o.Title)
            .Should().Equal("Reunión", "Reunión", "Reunión", "Nueva", "Nueva", "Nueva", "Nueva");
    }

    [Fact]
    public async Task Preview_CountsDiscardedOverrides_WithoutChanging()
    {
        var evt = await CreateAsync(Input(Start, Daily));
        await _app.Get<CancelOccurrenceHandler>().HandleAsync(new CancelOccurrenceCommand(evt.Id, Start.AddDays(5)), Ct);
        var saves = _app.Store.SaveCount;
        var preview = _app.Get<PreviewRecurrenceEditHandler>();
        var moved = Input(Start.AddDays(3).AddHours(1), Daily);

        foreach (var scope in new[] { RecurrenceEditScope.ThisAndFollowing, RecurrenceEditScope.EntireSeries })
        {
            var count = await preview.HandleAsync(
                new PreviewRecurrenceEditCommand(evt.Id, Start.AddDays(3), scope, moved), Ct);
            count.Should().Be(1);
        }

        _app.Store.SaveCount.Should().Be(saves);
        _app.Store.Events.Single().Overrides.Should().ContainSingle();
    }

    [Fact]
    public async Task EndSeries_FromMiddleTrims_FromFirstDeletes()
    {
        var evt = await CreateAsync(Input(Start, Daily));
        var handler = _app.Get<EndSeriesFromOccurrenceHandler>();

        await handler.HandleAsync(new EndSeriesFromOccurrenceCommand(evt.Id, Start.AddDays(2)), Ct);
        (await WeekAsync()).Occurrences.Should().HaveCount(2);

        await handler.HandleAsync(new EndSeriesFromOccurrenceCommand(evt.Id, Start), Ct);
        _app.Store.Events.Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateAndDeleteEvent()
    {
        var evt = await CreateAsync(Input(Start));

        var updated = await _app.Get<UpdateEventHandler>()
            .HandleAsync(new UpdateEventCommand(evt.Id, Input(Start.AddHours(2), title: "Cambiado")), Ct);
        updated.Title.Should().Be("Cambiado");

        await _app.Get<DeleteEventHandler>().HandleAsync(new DeleteEventCommand(evt.Id), Ct);
        _app.Store.Events.Should().BeEmpty();
        await FluentActions.Awaiting(() => _app.Get<DeleteEventHandler>().HandleAsync(new DeleteEventCommand(evt.Id), Ct))
            .Should().ThrowAsync<NotFoundException>();
    }
}
