using AngleSharp.Dom;
using Bunit;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using TaskOrganizer.Application;
using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Domain.Notes;
using TaskOrganizer.TestSupport;
using TaskOrganizer.Web.Components.Board;
using TaskOrganizer.Web.Services;

namespace TaskOrganizer.Web.Tests;

/// <summary>Tablero con la capa de aplicación real sobre repositorios en memoria.</summary>
public sealed class NotesBoardTests : BunitContext
{
    private readonly InMemoryStore _store = new();
    private readonly FakeTimeProvider _time = new();

    public NotesBoardTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services
            .AddApplication()
            .AddSingleton(_store)
            .AddSingleton<IClock>(new FakeClock())
            .AddScoped<IUnitOfWork, InMemoryUnitOfWork>()
            .AddScoped<INoteReader, InMemoryNoteRepository>()
            .AddScoped<INoteWriter, InMemoryNoteRepository>()
            .AddScoped<ICalendarEventReader, InMemoryCalendarRepository>()
            .AddScoped<ICalendarEventWriter, InMemoryCalendarRepository>()
            .AddSingleton<TimeProvider>(_time)
            .AddScoped<ToastService>()
            .AddSingleton<UseCaseRunner>()
            .AddScoped<TodoActions>();
    }

    private ToastService Toasts => Services.GetRequiredService<ToastService>();

    private Note Add(string title, PriorityLevel priority = PriorityLevel.Medium, long position = 1024)
    {
        var note = Note.Create(NoteTitle.Create(title), null, priority, null, DateTimeOffset.UnixEpoch);
        note.Reposition(new SortPosition(position), DateTimeOffset.UnixEpoch);
        _store.Notes.Add(note);
        return note;
    }

    private static List<string> Titles(IRenderedComponent<NotesBoard> board, PriorityLevel priority, string zone) =>
        board.FindAll($"[data-drop-group='{(int)priority}'] [data-zone='{zone}'] .note-title")
            .Select(e => e.TextContent)
            .ToList();

    private static IElement Card(IRenderedComponent<NotesBoard> board, Note note) =>
        board.Find($"[data-note-id='{note.Id}']");

    [Fact]
    public void Board_ShowsFourGroupsInOrder_WithCounters()
    {
        Add("uno");
        Add("dos", PriorityLevel.Urgent);

        var board = Render<NotesBoard>();

        board.FindAll(".group-header").Select(h => string.Join(' ', h.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))
            .Should().Equal("Urgente 1", "Medio 1", "Bajo 0", "Sin prioridad 0");
        board.FindAll(".group.empty").Should().HaveCount(2);
    }

    [Fact]
    public void Create_AddsNoteAtTheEndWithoutPriority()
    {
        Add("previa", PriorityLevel.None);
        var board = Render<NotesBoard>();

        board.Find(".page-actions button").Click();
        board.Find(".input-title").Change("Comprar pan");
        board.Find("dialog form").Submit();

        board.WaitForAssertion(() => Titles(board, PriorityLevel.None, "active").Should().Equal("previa", "Comprar pan"));
    }

    [Fact]
    public void Create_WithoutTitle_ShowsErrorAndSavesNothing()
    {
        var board = Render<NotesBoard>();

        board.Find(".page-actions button").Click();
        board.Find("dialog form").Submit();

        board.Find("[role=alert]").TextContent.Should().Contain("obligatorio");
        _store.Notes.Should().BeEmpty();
    }

    [Fact]
    public void Edit_InlineChangesTitleAndPriority()
    {
        var note = Add("antes");
        var board = Render<NotesBoard>();

        board.Find("button[aria-label=Editar]").Click();
        board.Find(".note.editing .input-title").Change("después");
        board.FindAll(".note.editing input[type=radio]")[0].Change("Urgent");
        board.Find(".note.editing form").Submit();

        board.WaitForAssertion(() => Titles(board, PriorityLevel.Urgent, "active").Should().Equal("después"));
        note.Priority.Should().Be(PriorityLevel.Urgent);
    }

    [Fact]
    public void Postpone_DimsAndMovesToPostponedZone_ThenResumes()
    {
        var note = Add("tarea");
        var board = Render<NotesBoard>();

        board.Find("button[aria-label=Posponer]").Click();
        board.WaitForAssertion(() => Titles(board, PriorityLevel.Medium, "postponed").Should().Equal("tarea"));
        Card(board, note).ClassList.Should().Contain("postponed");
        note.Status.Should().Be(NoteStatus.Postponed);

        board.Find("button[aria-label=Reanudar]").Click();
        board.WaitForAssertion(() => Titles(board, PriorityLevel.Medium, "active").Should().Equal("tarea"));
        note.Status.Should().Be(NoteStatus.Pending);
    }

    [Fact]
    public async Task Complete_RemovesNote_AndUndoPutsItBackInPlace()
    {
        Add("a", position: 1024);
        var b = Add("b", position: 2048);
        Add("c", position: 3072);
        var board = Render<NotesBoard>();

        Card(board, b).QuerySelector("[role=checkbox]")!.Click();
        _time.Advance(TimeSpan.FromMilliseconds(200));
        board.WaitForAssertion(() => Titles(board, PriorityLevel.Medium, "active").Should().Equal("a", "c"));
        board.WaitForAssertion(() => Toasts.Toasts.Should().ContainSingle());
        b.Status.Should().Be(NoteStatus.Completed);

        await board.InvokeAsync(() => Toasts.RunActionAsync(Toasts.Toasts[0].Id));

        board.WaitForAssertion(() => Titles(board, PriorityLevel.Medium, "active").Should().Equal("a", "b", "c"));
    }

    [Fact]
    public async Task Delete_IsDeferred_AndUndoKeepsTheNote()
    {
        var note = Add("tarea");
        var board = Render<NotesBoard>();

        board.Find("button[aria-label=Borrar]").Click();
        board.FindAll(".note").Should().BeEmpty();
        _store.Notes.Should().Contain(note);

        await board.InvokeAsync(() => Toasts.RunActionAsync(Toasts.Toasts[0].Id));

        board.WaitForAssertion(() => board.FindAll(".note").Should().ContainSingle());
    }

    [Fact]
    public async Task Delete_BecomesDefinitiveWhenTheToastExpires()
    {
        Add("tarea");
        var board = Render<NotesBoard>();

        board.Find("button[aria-label=Borrar]").Click();
        await board.InvokeAsync(() => Toasts.ExpireAsync(Toasts.Toasts[0].Id));

        _store.Notes.Should().BeEmpty();
    }

    [Fact]
    public async Task Drop_ReordersAndChangesPriority()
    {
        var a = Add("a", position: 1024);
        var b = Add("b", position: 2048);
        var low = Add("baja", PriorityLevel.Low);
        var board = Render<NotesBoard>();

        await board.InvokeAsync(() => board.Instance.OnDropAsync(low.Id, (int)PriorityLevel.Medium, a.Id, b.Id));

        Titles(board, PriorityLevel.Medium, "active").Should().Equal("a", "baja", "b");
        low.Priority.Should().Be(PriorityLevel.Medium);
        board.Find("[aria-live=polite]").TextContent.Should().Contain("movida a Medio, posición 2 de 3");
    }

    [Fact]
    public async Task Drop_RejectedByTheServer_RevertsAndWarns()
    {
        var active = Add("activa");
        var postponed = Add("pospuesta");
        postponed.Postpone(null, DateTimeOffset.UnixEpoch);
        var board = Render<NotesBoard>();

        await board.InvokeAsync(() => board.Instance.OnDropAsync(active.Id, (int)PriorityLevel.Low, postponed.Id, null));

        Titles(board, PriorityLevel.Medium, "active").Should().Equal("activa");
        Toasts.Toasts.Should().ContainSingle().Which.Message.Should().StartWith("No se pudo");
    }

    [Fact]
    public async Task Keyboard_MovesNoteBetweenGroups()
    {
        var note = Add("tarea");
        var board = Render<NotesBoard>();

        await board.InvokeAsync(() => board.Instance.OnKeyMoveAsync(note.Id, "ArrowLeft"));

        Titles(board, PriorityLevel.Urgent, "active").Should().Equal("tarea");
        note.Priority.Should().Be(PriorityLevel.Urgent);
    }
}
