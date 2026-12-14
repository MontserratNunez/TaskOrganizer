using Bunit;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using TaskOrganizer.Domain.Notes;
using TaskOrganizer.Web.Components.Layout;
using TaskOrganizer.Web.Components.Ui;

namespace TaskOrganizer.Web.Tests;

public sealed class ComponentTests : BunitContext
{
    [Fact]
    public void Icon_ReferencesSpriteSymbol_AndIsDecorative()
    {
        var cut = Render<Icon>(p => p.Add(x => x.Name, "pencil"));

        cut.Find("use").GetAttribute("href").Should().EndWith("icons/lucide-sprite.svg#pencil");
        cut.Find("svg").GetAttribute("aria-hidden").Should().Be("true");
    }

    [Fact]
    public void Button_AppliesVariant_AndRaisesClick()
    {
        var clicks = 0;
        var cut = Render<Button>(p => p
            .Add(x => x.Variant, ButtonVariant.Danger)
            .Add(x => x.OnClick, () => clicks++)
            .AddChildContent("Borrar"));

        var button = cut.Find("button");
        button.Click();

        button.ClassList.Should().Contain(["btn", "btn-danger"]);
        button.GetAttribute("type").Should().Be("button");
        clicks.Should().Be(1);
    }

    [Fact]
    public void IconButton_HasAccessibleName()
    {
        var cut = Render<IconButton>(p => p.Add(x => x.IconName, "trash-2").Add(x => x.Label, "Borrar nota"));

        cut.Find("button").GetAttribute("aria-label").Should().Be("Borrar nota");
    }

    [Theory]
    [InlineData(PriorityLevel.Urgent, "Urgente", "priority-urgent")]
    [InlineData(PriorityLevel.None, "Sin prioridad", "priority-none")]
    public void PriorityBadge_ShowsNameAndColorClass(PriorityLevel priority, string label, string css)
    {
        var cut = Render<PriorityBadge>(p => p.Add(x => x.Priority, priority).Add(x => x.ShowLabel, false));

        cut.Find(".priority").ClassList.Should().Contain(css);
        cut.Find(".visually-hidden").TextContent.Should().Be(label);
    }

    [Fact]
    public void ActionMenu_OpensRunsItemAndCloses()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var selected = 0;
        MenuAction[] items = [new("Editar", "pencil", () => { selected++; return Task.CompletedTask; })];
        var cut = Render<ActionMenu>(p => p.Add(x => x.Items, items));
        cut.FindAll("[role=menu]").Should().BeEmpty();

        cut.Find("button[aria-haspopup]").Click();
        cut.Find("button[aria-haspopup]").GetAttribute("aria-expanded").Should().Be("true");
        cut.Find("[role=menuitem]").Click();

        selected.Should().Be(1);
        cut.FindAll("[role=menu]").Should().BeEmpty();
    }

    [Fact]
    public void ActionMenu_ClosesWithEscape()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = Render<ActionMenu>(p => p.Add(x => x.Items, [new MenuAction("Editar", "pencil", () => Task.CompletedTask)]));

        cut.Find("button[aria-haspopup]").Click();
        cut.Find(".action-menu").KeyDown("Escape");

        cut.FindAll("[role=menu]").Should().BeEmpty();
    }

    [Fact]
    public void Modal_Closed_RendersNoContent()
    {
        var cut = Render<Modal>(p => p.Add(x => x.Title, "Confirmar").AddChildContent("<p>cuerpo</p>"));

        cut.Find("dialog").ClassList.Should().Contain("modal");
        cut.Find("dialog").InnerHtml.Trim().Should().BeEmpty();
    }

    [Fact]
    public void BottomSheet_Open_ShowsDialog_AndCloseButtonAsksToClose()
    {
        var module = JSInterop.SetupModule("./js/dialog.js");
        module.Mode = JSRuntimeMode.Loose;
        var closed = 0;

        var cut = Render<BottomSheet>(p => p
            .Add(x => x.Open, true)
            .Add(x => x.Title, "Nueva nota")
            .Add(x => x.OnClose, () => closed++)
            .AddChildContent("<p>cuerpo</p>"));
        cut.Find("button[aria-label=Cerrar]").Click();

        module.Invocations.Should().ContainSingle(i => i.Identifier == "show");
        cut.Find("dialog").ClassList.Should().Contain("sheet");
        cut.Find("h2").TextContent.Should().Be("Nueva nota");
        closed.Should().Be(1);
    }

    [Theory]
    [InlineData("", "TODO")]
    [InlineData("todo", "TODO")]
    [InlineData("history?q=informe", "Historial")]
    [InlineData("calendar?week=2026-12-14", "Calendario")]
    public void NavMenu_MarksCurrentSection(string url, string expected)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(url);

        var cut = Render<NavMenu>();

        cut.FindAll("a").Should().HaveCount(3);
        cut.Find("a[aria-current=page]").TextContent.Trim().Should().Be(expected);
    }
}
