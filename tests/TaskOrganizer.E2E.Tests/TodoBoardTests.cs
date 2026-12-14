using FluentAssertions;
using Microsoft.Playwright;

namespace TaskOrganizer.E2E.Tests;

public sealed class TodoBoardTests : IAsyncLifetime
{
    private const int Urgent = 0;
    private const int Medium = 1;
    private const int Low = 2;
    private const int None = 3;

    private readonly AppFixture _app = new();

    public Task InitializeAsync() => _app.StartAsync();

    public async Task DisposeAsync() => await _app.DisposeAsync();

    private static ILocator Titles(IPage page, int priority, string zone = "active") =>
        page.Locator($"[data-drop-group='{priority}'] [data-zone='{zone}'] [data-note-id] .note-title");

    private static ILocator Card(IPage page, string title) =>
        page.Locator("[data-note-id]").Filter(new LocatorFilterOptions { HasText = title });

    private static async Task ExpectTitlesAsync(IPage page, int priority, string[] expected, string zone = "active") =>
        await Assertions.Expect(Titles(page, priority, zone)).ToHaveTextAsync(expected);

    private static async Task CreateAsync(IPage page, string title)
    {
        await page.Locator(".page-actions button").ClickAsync();
        await page.Locator("dialog[open] .input-title").FillAsync(title);
        await page.Locator("dialog[open] button[type=submit]").ClickAsync();
        await Assertions.Expect(Card(page, title)).ToBeVisibleAsync();
    }

    private static async Task<(float X, float Y)> CenterAsync(ILocator locator)
    {
        var box = await locator.BoundingBoxAsync() ?? throw new InvalidOperationException("Elemento no visible.");
        return (box.X + (box.Width / 2), box.Y + (box.Height / 2));
    }

    /// <summary>Arrastra desde el asa hasta un punto relativo (0 = arriba, 1 = abajo) del destino.</summary>
    private static async Task MouseDragAsync(IPage page, ILocator card, ILocator target, float relativeY)
    {
        var from = await CenterAsync(card.Locator("[data-drag-handle]"));
        var box = (await target.BoundingBoxAsync())!;
        await page.Mouse.MoveAsync(from.X, from.Y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(box.X + (box.Width / 2), box.Y + (box.Height * relativeY), new MouseMoveOptions { Steps = 12 });
        await page.Mouse.UpAsync();
    }

    private static Task TouchAsync(ICDPSession session, string type, params (float X, float Y)[] points) =>
        session.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object>
        {
            ["type"] = type,
            ["touchPoints"] = points.Select(p => new { x = p.X, y = p.Y }).ToArray(),
        });

    private static async Task TouchDragAsync(IPage page, (float X, float Y) from, (float X, float Y) to, int holdMilliseconds)
    {
        var session = await page.Context.NewCDPSessionAsync(page);
        await TouchAsync(session, "touchStart", from);
        await page.WaitForTimeoutAsync(holdMilliseconds);
        for (var step = 1; step <= 8; step++)
        {
            await TouchAsync(session, "touchMove", (from.X + ((to.X - from.X) * step / 8), from.Y + ((to.Y - from.Y) * step / 8)));
        }

        await TouchAsync(session, "touchEnd");
    }

    [Fact]
    public async Task Mouse_ReordersWithinGroup_AndPersists()
    {
        var page = await _app.OpenBoardAsync();
        await CreateAsync(page, "primera");
        await CreateAsync(page, "segunda");

        await MouseDragAsync(page, Card(page, "segunda"), Card(page, "primera"), 0.2f);

        await ExpectTitlesAsync(page, None, ["segunda", "primera"]);
        await page.ReloadAsync();
        await ExpectTitlesAsync(page, None, ["segunda", "primera"]);
    }

    [Fact]
    public async Task Mouse_DragToEmptyGroup_ChangesPriority()
    {
        var page = await _app.OpenBoardAsync();
        await CreateAsync(page, "tarea");

        await MouseDragAsync(page, Card(page, "tarea"), page.Locator($"[data-drop-group='{Urgent}'] .group-header"), 0.5f);

        await ExpectTitlesAsync(page, Urgent, ["tarea"]);
        await page.ReloadAsync();
        await ExpectTitlesAsync(page, Urgent, ["tarea"]);
    }

    [Fact]
    public async Task Keyboard_AltArrows_MoveAndKeepFocus()
    {
        var page = await _app.OpenBoardAsync();
        await CreateAsync(page, "tarea");

        await Card(page, "tarea").FocusAsync();
        await page.Keyboard.PressAsync("Alt+ArrowLeft");
        await ExpectTitlesAsync(page, Low, ["tarea"]);
        await Assertions.Expect(Card(page, "tarea")).ToBeFocusedAsync();

        new Uri(page.Url).AbsolutePath.Should().Be("/todo", "Alt+Izquierda no debe navegar atrás");
        await Assertions.Expect(page.Locator(".board [data-note-id]")).ToHaveCountAsync(1);
        await Assertions.Expect(Titles(page, None)).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task PostponeCompleteAndDelete_WithUndo()
    {
        var page = await _app.OpenBoardAsync();
        await CreateAsync(page, "alfa");
        await CreateAsync(page, "beta");

        await Card(page, "alfa").HoverAsync();
        await Card(page, "alfa").Locator(".row-actions [aria-label=Posponer]").ClickAsync();
        await ExpectTitlesAsync(page, None, ["alfa"], "postponed");

        await Card(page, "beta").Locator("[role=checkbox]").ClickAsync();
        await Assertions.Expect(Card(page, "beta")).ToHaveCountAsync(0);
        await page.Locator(".toast-action").ClickAsync();
        await ExpectTitlesAsync(page, None, ["beta"]);

        await Card(page, "beta").HoverAsync();
        await Card(page, "beta").Locator(".row-actions [aria-label=Borrar]").ClickAsync();
        await Assertions.Expect(Card(page, "beta")).ToHaveCountAsync(0);
        await page.Locator(".toast-action").Last.ClickAsync();
        await ExpectTitlesAsync(page, None, ["beta"]);
    }

    [Fact]
    public async Task Dialog_ClosesWithEscape_AndReopens()
    {
        var page = await _app.OpenBoardAsync();

        await page.Locator(".page-actions button").ClickAsync();
        await Assertions.Expect(page.Locator("dialog[open] .input-title")).ToBeFocusedAsync();
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(page.Locator("dialog[open]")).ToHaveCountAsync(0);

        await CreateAsync(page, "tras cerrar");
    }

    [Fact]
    public async Task Touch_LongPress_DragsToAnotherGroup_ButSwipeDoesNot()
    {
        var page = await _app.OpenBoardAsync(mobile: true);
        await CreateAsync(page, "tarea");
        var handle = Card(page, "tarea").Locator("[data-drag-handle]");
        var header = page.Locator($"[data-drop-group='{Medium}'] .group-header");

        // Deslizar sin mantener pulsado es scroll, no arrastre.
        await TouchDragAsync(page, await CenterAsync(handle), await CenterAsync(header), holdMilliseconds: 30);
        await page.WaitForTimeoutAsync(300);
        await ExpectTitlesAsync(page, None, ["tarea"]);

        await TouchDragAsync(page, await CenterAsync(handle), await CenterAsync(header), holdMilliseconds: 450);
        await ExpectTitlesAsync(page, Medium, ["tarea"]);
    }

    [Fact]
    public async Task Touch_ActionsAreInTheEllipsisMenu()
    {
        var page = await _app.OpenBoardAsync(mobile: true);
        await CreateAsync(page, "tarea");

        await Assertions.Expect(Card(page, "tarea").Locator(".row-actions")).ToBeHiddenAsync();
        await Card(page, "tarea").Locator("[aria-haspopup=menu]").TapAsync();
        await page.Locator("[role=menuitem]").Filter(new LocatorFilterOptions { HasText = "Posponer" }).TapAsync();

        await ExpectTitlesAsync(page, None, ["tarea"], "postponed");
    }
}
