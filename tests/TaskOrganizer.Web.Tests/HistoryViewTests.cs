using Bunit;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using TaskOrganizer.Application;
using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Domain.Notes;
using TaskOrganizer.TestSupport;
using TaskOrganizer.Web.Components.HistoryBoard;
using TaskOrganizer.Web.Services;

namespace TaskOrganizer.Web.Tests;

/// <summary>Historial con la capa de aplicación real sobre repositorios en memoria.</summary>
public sealed class HistoryViewTests : BunitContext
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    private readonly InMemoryStore _store = new();
    private readonly FakeTimeProvider _time = new();

    public HistoryViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services
            .AddApplication()
            .AddSingleton(_store)
            .AddSingleton<IClock>(new FakeClock { UtcNow = Now })
            .AddScoped<IUnitOfWork, InMemoryUnitOfWork>()
            .AddScoped<INoteReader, InMemoryNoteRepository>()
            .AddScoped<INoteWriter, InMemoryNoteRepository>()
            .AddScoped<ICalendarEventReader, InMemoryCalendarRepository>()
            .AddScoped<ICalendarEventWriter, InMemoryCalendarRepository>()
            .AddSingleton<TimeProvider>(_time)
            .AddScoped<ToastService>()
            .AddSingleton<UseCaseRunner>()
            .AddScoped<TodoActions>()
            .AddScoped<HistoryActions>();
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    private Note Completed(string title, PriorityLevel priority = PriorityLevel.Medium, int daysAgo = 0)
    {
        var at = Now.AddDays(-daysAgo).AddMinutes(-_store.Notes.Count);
        var note = Note.Create(NoteTitle.Create(title), null, priority, null, at);
        note.Complete(at);
        _store.Notes.Add(note);
        return note;
    }

    private static List<string> Titles(IRenderedComponent<HistoryView> view) =>
        view.FindAll(".history-item .note-title").Select(e => e.TextContent).ToList();

    [Fact]
    public void EmptyHistory_ShowsMessage()
    {
        var view = Render<HistoryView>();

        view.Find(".empty-state").TextContent.Should().Contain("Aún no hay notas completadas");
    }

    [Fact]
    public void Notes_AreGroupedByPriority_NewestFirst()
    {
        Completed("medio antiguo", daysAgo: 2);
        Completed("medio reciente", daysAgo: 1);
        Completed("urgente", PriorityLevel.Urgent, daysAgo: 3);

        var view = Render<HistoryView>();

        Titles(view).Should().Equal("urgente", "medio reciente", "medio antiguo");
        view.FindAll("[data-history-group]").Should().HaveCount(2);
        view.Find(".note-date time").TextContent.Should().Contain("2026");
    }

    [Fact]
    public void Filters_AreReadFromTheUrl()
    {
        Completed("hoy", PriorityLevel.Urgent);
        Completed("hace un mes", PriorityLevel.Urgent, daysAgo: 30);
        Completed("baja", PriorityLevel.Low);
        Navigation.NavigateTo("history?from=2026-12-14&to=2026-12-14&p=urgent");

        var view = Render<HistoryView>();

        Titles(view).Should().Equal("hoy");
        view.Find(".date-from").GetAttribute("value").Should().Be("2026-12-14");
    }

    [Fact]
    public void PriorityChip_HidesTheGroup()
    {
        Completed("urgente", PriorityLevel.Urgent);
        Completed("medio");
        var view = Render<HistoryView>();

        view.Find(".priority-chip.priority-urgent").Click();

        view.WaitForAssertion(() => Titles(view).Should().Equal("medio"));
        view.Find(".priority-chip.priority-urgent").GetAttribute("aria-pressed").Should().Be("false");
        JSInterop.Invocations["replaceQuery"][^1].Arguments[1].Should().Be("?p=medium,low,none");
    }

    [Fact]
    public void Search_WaitsBeforeQuerying_AndIgnoresAccents()
    {
        Completed("Canción nueva");
        Completed("informe");
        var view = Render<HistoryView>();

        view.Find("input[type=search]").Input("cancion");
        _time.Advance(TimeSpan.FromMilliseconds(200));
        Titles(view).Should().HaveCount(2);

        _time.Advance(TimeSpan.FromMilliseconds(100));
        view.WaitForAssertion(() => Titles(view).Should().Equal("Canción nueva"));
    }

    [Fact]
    public void NoMatches_OffersToClearFilters()
    {
        Completed("antigua", daysAgo: 10);
        Navigation.NavigateTo("history?from=2026-12-14");
        var view = Render<HistoryView>();

        view.Find(".empty-state").TextContent.Should().Contain("coincide");
        view.FindAll("button").Single(b => b.TextContent.Trim() == "Quitar filtros").Click();

        view.WaitForAssertion(() => Titles(view).Should().Equal("antigua"));
    }

    [Fact]
    public void LoadMore_AppendsTheNextPage()
    {
        for (var i = 0; i < 60; i++)
        {
            Completed($"nota {i:00}");
        }

        var view = Render<HistoryView>();
        Titles(view).Should().HaveCount(50);

        view.Find(".load-more").Click();

        view.WaitForAssertion(() => Titles(view).Should().HaveCount(60).And.OnlyHaveUniqueItems());
        view.FindAll(".load-more").Should().BeEmpty();
    }

    [Fact]
    public void Reopen_ReturnsTheNoteToTheTodo()
    {
        var note = Completed("tarea");
        var view = Render<HistoryView>();

        view.Find("button[aria-label=Reabrir]").Click();

        view.WaitForAssertion(() => note.Status.Should().Be(NoteStatus.Pending));
        Titles(view).Should().BeEmpty();
    }

    [Fact]
    public void Delete_AsksForConfirmationFirst()
    {
        var note = Completed("tarea");
        var view = Render<HistoryView>();

        view.Find("button[aria-label='Borrar definitivamente']").Click();
        view.Find("dialog").TextContent.Should().Contain("no se puede deshacer");
        _store.Notes.Should().Contain(note);

        view.Find(".confirm-delete").Click();

        view.WaitForAssertion(() => _store.Notes.Should().BeEmpty());
        Titles(view).Should().BeEmpty();
    }
}
