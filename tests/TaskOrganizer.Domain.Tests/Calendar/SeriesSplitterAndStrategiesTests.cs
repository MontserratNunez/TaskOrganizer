using FluentAssertions;
using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Domain.Calendar.Recurrence;
using TaskOrganizer.Domain.Calendar.Recurrence.Editing;
using TaskOrganizer.Domain.Common;
using static TaskOrganizer.Domain.Tests.Calendar.TestData;

namespace TaskOrganizer.Domain.Tests.Calendar;

public class SeriesSplitterAndStrategiesTests
{
    private static readonly DateTimeOffset First = Utc(2026, 12, 1);
    private static readonly DateTimeOffset Cut = Utc(2026, 12, 10);
    private static readonly SeriesSplitter Splitter = new(Expander);
    private static readonly DateRange December = new(Utc(2026, 12, 1, 0), Utc(2027, 1, 1, 0));

    [Fact]
    public void Split_EndsOriginalBeforeCut_AndCreatesNewSeriesFromCut()
    {
        var evt = DailyEvent(First);
        var result = Splitter.Split(evt, Cut, Details(Cut, Daily(), title: "Nueva"));

        result.NewSeries.Should().NotBeNull();
        result.Original.Recurrence!.Until.Should().Be(Cut.AddTicks(-1));
        result.NewSeries!.Start.Should().Be(Cut);
        result.NewSeries.Title.Should().Be("Nueva");
        result.NewSeries.Id.Should().NotBe(evt.Id);
        evt.GetOccurrences(December, Expander).Should().HaveCount(9).And.OnlyContain(o => o.Title == "Reunión");
        result.NewSeries.GetOccurrences(December, Expander).Should().HaveCount(22);
    }

    [Fact]
    public void Split_FirstOccurrence_EditsWholeSeriesInstead()
    {
        var evt = DailyEvent(First);
        var result = Splitter.Split(evt, First, Details(First, Daily(), title: "Todo"));

        result.NewSeries.Should().BeNull();
        evt.Title.Should().Be("Todo");
        evt.Recurrence!.Until.Should().BeNull();
    }

    [Fact]
    public void Split_WithCount_NewSeriesKeepsRemainingRepetitions()
    {
        var rule = Daily(count: 10);
        var evt = CalendarEvent.Create(Details(First, rule));
        var cut = Utc(2026, 12, 5);
        var result = Splitter.Split(evt, cut, Details(cut, rule, title: "N"));

        result.NewSeries!.Recurrence!.Count.Should().Be(6);
        result.Original.Recurrence!.Count.Should().BeNull();
        result.Original.GetOccurrences(December, Expander).Should().HaveCount(4);
        result.NewSeries.GetOccurrences(December, Expander).Should().HaveCount(6);
    }

    [Fact]
    public void Split_WithUntil_NewSeriesKeepsSameEnd()
    {
        var until = Utc(2026, 12, 20);
        var rule = Daily(until: until);
        var evt = CalendarEvent.Create(Details(First, rule));
        var result = Splitter.Split(evt, Cut, Details(Cut, rule));

        result.NewSeries!.Recurrence!.Until.Should().Be(until);
    }

    [Fact]
    public void Split_ChangedRule_UsesRuleFromDetails()
    {
        var evt = DailyEvent(First);
        var result = Splitter.Split(evt, Cut, Details(Cut, Daily(interval: 3)));
        result.NewSeries!.Recurrence!.Interval.Should().Be(3);
    }

    [Fact]
    public void Split_KeepsEarlierOverridesInOriginal_AndMovesLaterOnesWhenScheduleUnchanged()
    {
        var evt = DailyEvent(First);
        evt.CancelOccurrence(Utc(2026, 12, 3), Expander);
        evt.EditOccurrence(Utc(2026, 12, 15), Details(Utc(2026, 12, 15), title: "Especial"), Expander);

        var result = Splitter.Split(evt, Cut, Details(Cut, Daily(), title: "Nueva"));

        result.DiscardedOverrides.Should().Be(0);
        result.Original.Overrides.Should().ContainSingle().Which.OriginalStart.Should().Be(Utc(2026, 12, 3));
        var moved = result.NewSeries!.Overrides.Should().ContainSingle().Subject;
        moved.OriginalStart.Should().Be(Utc(2026, 12, 15));
        moved.EventId.Should().Be(result.NewSeries.Id);
        result.NewSeries.GetOccurrences(December, Expander).Single(o => o.OriginalStart.Day == 15).Title.Should().Be("Especial");
    }

    [Fact]
    public void Split_ScheduleChanged_DiscardsLaterOverrides_AndPreviewMatches()
    {
        var evt = DailyEvent(First);
        evt.CancelOccurrence(Utc(2026, 12, 3), Expander);
        evt.CancelOccurrence(Utc(2026, 12, 15), Expander);
        evt.CancelOccurrence(Utc(2026, 12, 16), Expander);
        var changed = Details(Utc(2026, 12, 10, 12), Daily());

        Splitter.CountDiscardedOverrides(evt, Cut, changed).Should().Be(2);
        var result = Splitter.Split(evt, Cut, changed);

        result.DiscardedOverrides.Should().Be(2);
        result.NewSeries!.Overrides.Should().BeEmpty();
        result.Original.Overrides.Should().ContainSingle();
    }

    [Fact]
    public void Split_NotAnOccurrence_Throws()
    {
        var evt = DailyEvent(First, count: 3);
        FluentActions.Invoking(() => Splitter.Split(evt, Utc(2026, 12, 20), Details(Utc(2026, 12, 20))))
            .Should().Throw<InvalidRecurrenceException>();
    }

    [Fact]
    public void Split_SingleEvent_Throws()
    {
        var evt = CalendarEvent.Create(Details(First));
        FluentActions.Invoking(() => Splitter.Split(evt, First, Details(First)))
            .Should().Throw<InvalidRecurrenceException>();
    }

    [Fact]
    public void Split_CopiesNotesFromDetailsToNewSeries()
    {
        var note = Guid.NewGuid();
        var evt = CalendarEvent.Create(Details(First, Daily(), notes: [note]));
        var result = Splitter.Split(evt, Cut, Details(Cut, Daily(), notes: [note]));
        result.NewSeries!.LinkedNoteIds.Should().Equal(note);
        result.Original.LinkedNoteIds.Should().Equal(note);
    }

    [Fact]
    public void ThisOccurrenceStrategy_EditAndDelete()
    {
        var strategy = new ThisOccurrenceEditStrategy(Expander);
        var evt = DailyEvent(First);

        strategy.Edit(evt, Cut, Details(Cut, title: "Una")).DiscardedOverrides.Should().Be(0);
        evt.Overrides.Should().ContainSingle();

        strategy.Delete(evt, Cut).OriginalDeleted.Should().BeFalse();
        evt.Overrides.Single().IsCancelled.Should().BeTrue();
        strategy.Scope.Should().Be(RecurrenceEditScope.ThisOccurrence);
    }

    [Fact]
    public void ThisAndFollowingStrategy_Delete_EndsSeriesBeforeOccurrence()
    {
        var strategy = new ThisAndFollowingEditStrategy(Expander, Splitter);
        var evt = DailyEvent(First);

        var result = strategy.Delete(evt, Cut);
        result.OriginalDeleted.Should().BeFalse();
        evt.Recurrence!.Until.Should().Be(Cut.AddTicks(-1));
    }

    [Fact]
    public void ThisAndFollowingStrategy_DeleteFirst_DeletesWholeSeries()
    {
        var strategy = new ThisAndFollowingEditStrategy(Expander, Splitter);
        strategy.Delete(DailyEvent(First), First).OriginalDeleted.Should().BeTrue();
    }

    [Fact]
    public void ThisAndFollowingStrategy_Edit_Splits()
    {
        var strategy = new ThisAndFollowingEditStrategy(Expander, Splitter);
        var result = strategy.Edit(DailyEvent(First), Cut, Details(Cut, Daily(), title: "N"));
        result.Created.Should().NotBeNull();
        result.Created!.Title.Should().Be("N");
        strategy.Scope.Should().Be(RecurrenceEditScope.ThisAndFollowing);
    }

    [Fact]
    public void EntireSeriesStrategy_EditAndDelete()
    {
        var strategy = new EntireSeriesEditStrategy();
        var evt = DailyEvent(First);
        evt.CancelOccurrence(Cut, Expander);

        var details = Details(First, Daily(interval: 2));
        strategy.PreviewDiscardedOverrides(evt, Cut, details).Should().Be(1);
        strategy.Edit(evt, Cut, details).DiscardedOverrides.Should().Be(1);
        strategy.Delete(evt, Cut).OriginalDeleted.Should().BeTrue();
        strategy.Scope.Should().Be(RecurrenceEditScope.EntireSeries);
    }
}
