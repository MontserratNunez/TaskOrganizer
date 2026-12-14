using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace TaskOrganizer.E2E.Tests;

public sealed partial class HistoryTests : IAsyncLifetime
{
    private readonly AppFixture _app = new();

    public Task InitializeAsync() => _app.StartAsync();

    public async Task DisposeAsync() => await _app.DisposeAsync();

    private static ILocator Items(IPage page) => page.Locator(".history-item .note-title");

    private static async Task CreateCompletedAsync(IPage page, string title)
    {
        await page.Locator(".page-actions button").ClickAsync();
        await page.Locator("dialog[open] .input-title").FillAsync(title);
        await page.Locator("dialog[open] button[type=submit]").ClickAsync();
        var card = page.Locator(".board [data-note-id]").Filter(new LocatorFilterOptions { HasText = title });
        await card.Locator("[role=checkbox]").ClickAsync();
        await Assertions.Expect(card).ToHaveCountAsync(0);
    }

    private static async Task GoToAsync(IPage page, string section)
    {
        await page.Locator(".nav-link").Filter(new LocatorFilterOptions { HasText = section }).ClickAsync();
        await page.WaitForSelectorAsync(section == "TODO" ? ".board[data-ready]" : ".history[data-ready]");
    }

    [Fact]
    public async Task Search_KeepsFocusAndSurvivesReload_ThenReopen()
    {
        var page = await _app.OpenBoardAsync();
        await CreateCompletedAsync(page, "Canción");
        await CreateCompletedAsync(page, "informe");
        await GoToAsync(page, "Historial");
        await Assertions.Expect(Items(page)).ToHaveTextAsync(["informe", "Canción"]);

        var search = page.Locator("input[type=search]");
        await search.PressSequentiallyAsync("cancion", new LocatorPressSequentiallyOptions { Delay = 60 });
        await Assertions.Expect(Items(page)).ToHaveTextAsync(["Canción"]);
        await Assertions.Expect(page).ToHaveURLAsync(SearchInUrl());
        await Assertions.Expect(search).ToBeFocusedAsync();
        await Assertions.Expect(search).ToHaveValueAsync("cancion");

        await page.ReloadAsync();
        await page.WaitForSelectorAsync(".history[data-ready]");
        await Assertions.Expect(search).ToHaveValueAsync("cancion");
        await Assertions.Expect(Items(page)).ToHaveTextAsync(["Canción"]);

        await page.Locator(".history-item").HoverAsync();
        await page.Locator(".history-item .row-actions [aria-label=Reabrir]").ClickAsync();
        await Assertions.Expect(Items(page)).ToHaveCountAsync(0);

        await GoToAsync(page, "TODO");
        await Assertions.Expect(page.Locator(".board .note-title")).ToHaveTextAsync(["Canción"]);
    }

    [Fact]
    public async Task Filters_AreRestoredByBack_AndClearedByTheNavLink()
    {
        var page = await _app.OpenBoardAsync();
        await CreateCompletedAsync(page, "tarea");
        await GoToAsync(page, "Historial");

        await page.Locator(".priority-chip.priority-none").ClickAsync();
        await Assertions.Expect(Items(page)).ToHaveCountAsync(0);
        await Assertions.Expect(page).ToHaveURLAsync(PriorityInUrl());

        await GoToAsync(page, "TODO");
        await page.GoBackAsync();
        await page.WaitForSelectorAsync(".history[data-ready]");
        await Assertions.Expect(page).ToHaveURLAsync(PriorityInUrl());
        await Assertions.Expect(Items(page)).ToHaveCountAsync(0);

        await GoToAsync(page, "Historial");
        await Assertions.Expect(Items(page)).ToHaveTextAsync(["tarea"]);
        await Assertions.Expect(page.Locator(".priority-chip[aria-pressed=true]")).ToHaveCountAsync(4);
    }

    [Fact]
    public async Task Mobile_DeletePermanently_FromTheMenu()
    {
        var page = await _app.OpenBoardAsync(mobile: true);
        await CreateCompletedAsync(page, "tarea");
        await GoToAsync(page, "Historial");

        await page.Locator(".history-item [aria-haspopup=menu]").TapAsync();
        await page.Locator("[role=menuitem]").Filter(new LocatorFilterOptions { HasText = "Borrar" }).TapAsync();
        await page.Locator("dialog[open] .confirm-delete").TapAsync();
        await Assertions.Expect(Items(page)).ToHaveCountAsync(0);

        await page.ReloadAsync();
        await page.WaitForSelectorAsync(".history[data-ready]");
        await Assertions.Expect(page.Locator(".history .empty-state")).ToBeVisibleAsync();
    }

    [GeneratedRegex(@"/history\?q=cancion$")]
    private static partial Regex SearchInUrl();

    [GeneratedRegex(@"/history\?p=urgent,medium,low$")]
    private static partial Regex PriorityInUrl();
}
