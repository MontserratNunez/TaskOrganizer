using Bunit;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using TaskOrganizer.Web.Components.Ui;
using TaskOrganizer.Web.Services;

namespace TaskOrganizer.Web.Tests;

public sealed class ToastTests : BunitContext
{
    private readonly FakeTimeProvider _time = new();
    private readonly ToastService _toasts;
    private int _undone;
    private int _committed;

    public ToastTests()
    {
        _toasts = new ToastService(_time);
        Services.AddSingleton(_toasts);
    }

    private IRenderedComponent<ToastHost> ShowToast()
    {
        var cut = Render<ToastHost>();
        _toasts.Show(
            "Nota borrada",
            "Deshacer",
            () => { _undone++; return Task.CompletedTask; },
            () => { _committed++; return Task.CompletedTask; });
        cut.WaitForElement(".toast");
        return cut;
    }

    [Fact]
    public void Undo_CancelsDeferredOperation()
    {
        var cut = ShowToast();

        cut.Find(".toast-action").Click();
        _time.Advance(TimeSpan.FromSeconds(10));

        _undone.Should().Be(1);
        _committed.Should().Be(0);
        cut.FindAll(".toast").Should().BeEmpty();
    }

    [Fact]
    public void Expiry_AfterFiveSeconds_CommitsAndRemovesToast()
    {
        var cut = ShowToast();

        _time.Advance(TimeSpan.FromSeconds(4));
        _committed.Should().Be(0);
        _time.Advance(TimeSpan.FromSeconds(1));

        cut.WaitForAssertion(() => cut.FindAll(".toast").Should().BeEmpty());
        _committed.Should().Be(1);
        _undone.Should().Be(0);
    }

    [Fact]
    public void Close_CommitsImmediately()
    {
        var cut = ShowToast();

        cut.Find("button[aria-label='Cerrar aviso']").Click();
        _time.Advance(TimeSpan.FromSeconds(10));

        _committed.Should().Be(1);
    }

    [Fact]
    public void Host_IsAPoliteLiveRegion()
    {
        var region = Render<ToastHost>().Find(".toasts");

        region.GetAttribute("aria-live").Should().Be("polite");
    }
}
