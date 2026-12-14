using FluentAssertions;
using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Domain.Common;
using static TaskOrganizer.Domain.Tests.Calendar.TestData;

namespace TaskOrganizer.Domain.Tests.Calendar;

public class CalendarEventTests
{
    private static readonly DateTimeOffset Day1 = Utc(2026, 12, 14);
    private static readonly DateRange Week = Days(Utc(2026, 12, 14, 0), 7);

    [Fact]
    public void Create_Validates()
    {
        FluentActions.Invoking(() => CalendarEvent.Create(Details(Day1, title: " "))).Should().Throw<DomainException>();
        FluentActions.Invoking(() => CalendarEvent.Create(Details(Day1, hours: 0))).Should().Throw<DomainException>();
        FluentActions.Invoking(() => CalendarEvent.Create(Details(Day1, zone: "No/Existe"))).Should().Throw<DomainException>();
        FluentActions.Invoking(() => CalendarEvent.Create(Details(Day1, Daily(until: Day1.AddDays(-1)))))
            .Should().Throw<InvalidRecurrenceException>();
    }

    [Fact]
    public void SingleEvent_AppearsOnlyInItsRange()
    {
        var evt = CalendarEvent.Create(Details(Day1));
        evt.GetOccurrences(Week, Expander).Should().ContainSingle().Which.IsRecurring.Should().BeFalse();
        evt.GetOccurrences(Days(Utc(2026, 12, 21, 0), 7), Expander).Should().BeEmpty();
    }

    [Fact]
    public void Series_ProducesOneOccurrencePerDay()
    {
        var evt = DailyEvent(Day1);
        evt.GetOccurrences(Week, Expander).Should().HaveCount(7).And.OnlyContain(o => o.IsRecurring && !o.IsModified);
    }

    [Fact]
    public void EditOccurrence_AppliesOnlyToThatOccurrence()
    {
        var evt = DailyEvent(Day1);
        var target = Utc(2026, 12, 16);
        evt.EditOccurrence(target, Details(target, title: "Cambiada", description: "x"), Expander);

        var occurrences = evt.GetOccurrences(Week, Expander);
        occurrences.Should().HaveCount(7);
        var edited = occurrences.Single(o => o.OriginalStart == target);
        edited.Title.Should().Be("Cambiada");
        edited.Description.Should().Be("x");
        edited.IsModified.Should().BeTrue();
        occurrences.Where(o => o != edited).Should().OnlyContain(o => o.Title == "Reunión" && !o.IsModified);
    }

    [Fact]
    public void EditOccurrence_OnlyStoresDifferingFields()
    {
        var evt = DailyEvent(Day1);
        var target = Utc(2026, 12, 16);
        evt.EditOccurrence(target, Details(target, title: "Cambiada"), Expander);

        var ov = evt.Overrides.Single();
        ov.Title.Should().Be("Cambiada");
        ov.Start.Should().BeNull();
        ov.End.Should().BeNull();
        ov.LinkedNoteIds.Should().BeNull();
    }

    [Fact]
    public void EditOccurrence_BackToSeriesValues_RemovesOverride()
    {
        var evt = DailyEvent(Day1);
        var target = Utc(2026, 12, 16);
        evt.EditOccurrence(target, Details(target, title: "Cambiada"), Expander);
        evt.EditOccurrence(target, Details(target), Expander);
        evt.Overrides.Should().BeEmpty();
    }

    [Fact]
    public void EditOccurrence_MovedToNextWeek_AppearsThere_AndNotInOriginalWeek()
    {
        var evt = DailyEvent(Day1);
        var target = Utc(2026, 12, 16);
        var moved = Utc(2026, 12, 23, 15);
        evt.EditOccurrence(target, Details(moved), Expander);

        evt.GetOccurrences(Week, Expander).Should().HaveCount(6).And.NotContain(o => o.OriginalStart == target);
        var nextWeek = evt.GetOccurrences(Days(Utc(2026, 12, 21, 0), 7), Expander);
        nextWeek.Should().Contain(o => o.OriginalStart == target && o.Start == moved);
    }

    [Fact]
    public void EditOccurrence_NotARealOccurrence_Throws()
    {
        var evt = DailyEvent(Day1, count: 2);
        FluentActions.Invoking(() => evt.EditOccurrence(Utc(2026, 12, 20), Details(Utc(2026, 12, 20)), Expander))
            .Should().Throw<InvalidRecurrenceException>();
    }

    [Fact]
    public void EditOccurrence_OnSingleEvent_Throws()
    {
        var evt = CalendarEvent.Create(Details(Day1));
        FluentActions.Invoking(() => evt.EditOccurrence(Day1, Details(Day1), Expander))
            .Should().Throw<InvalidRecurrenceException>();
    }

    [Fact]
    public void EditOccurrence_CanOverrideNotes()
    {
        var note = Guid.NewGuid();
        var evt = DailyEvent(Day1);
        var target = Utc(2026, 12, 16);
        evt.EditOccurrence(target, Details(target, notes: [note]), Expander);

        var occurrences = evt.GetOccurrences(Week, Expander);
        occurrences.Single(o => o.OriginalStart == target).LinkedNoteIds.Should().Equal(note);
        occurrences.Count(o => o.LinkedNoteIds.Count == 0).Should().Be(6);
    }

    [Fact]
    public void CancelOccurrence_HidesIt_AndRestoreBringsItBack()
    {
        var evt = DailyEvent(Day1);
        var target = Utc(2026, 12, 16);
        evt.CancelOccurrence(target, Expander);
        evt.GetOccurrences(Week, Expander).Should().HaveCount(6).And.NotContain(o => o.OriginalStart == target);

        evt.RestoreOccurrence(target).Should().BeTrue();
        evt.GetOccurrences(Week, Expander).Should().HaveCount(7);
        evt.RestoreOccurrence(target).Should().BeFalse();
    }

    [Fact]
    public void EditOccurrence_WhenCancelled_Throws()
    {
        var evt = DailyEvent(Day1);
        var target = Utc(2026, 12, 16);
        evt.CancelOccurrence(target, Expander);
        FluentActions.Invoking(() => evt.EditOccurrence(target, Details(target, title: "x"), Expander))
            .Should().Throw<DomainException>();
    }

    [Fact]
    public void EditSeries_ContentOnly_KeepsOverrides_AndSeriesValuesFlowThrough()
    {
        var evt = DailyEvent(Day1);
        var target = Utc(2026, 12, 16);
        evt.EditOccurrence(target, Details(target, title: "Solo esta"), Expander);

        var discarded = evt.EditSeries(Details(Day1, Daily(), title: "Nuevo título", description: "nueva"));

        discarded.Should().Be(0);
        var occurrences = evt.GetOccurrences(Week, Expander);
        occurrences.Single(o => o.OriginalStart == target).Title.Should().Be("Solo esta");
        occurrences.Single(o => o.OriginalStart == target).Description.Should().Be("nueva");
        occurrences.Where(o => o.OriginalStart != target).Should().OnlyContain(o => o.Title == "Nuevo título");
    }

    [Fact]
    public void EditSeries_ContentMatchingOverride_RemovesEmptyOverride()
    {
        var evt = DailyEvent(Day1);
        var target = Utc(2026, 12, 16);
        evt.EditOccurrence(target, Details(target, title: "Igual"), Expander);
        evt.EditSeries(Details(Day1, Daily(), title: "Igual"));
        evt.Overrides.Should().BeEmpty();
    }

    [Fact]
    public void EditSeries_ScheduleChange_DiscardsOverrides_AndPreviewMatches()
    {
        var evt = DailyEvent(Day1);
        evt.CancelOccurrence(Utc(2026, 12, 16), Expander);
        evt.EditOccurrence(Utc(2026, 12, 17), Details(Utc(2026, 12, 17), title: "x"), Expander);
        var changed = Details(Utc(2026, 12, 14, 11), Daily());

        evt.CountOverridesDiscardedByEditSeries(changed).Should().Be(2);
        evt.EditSeries(changed).Should().Be(2);
        evt.Overrides.Should().BeEmpty();
    }

    [Fact]
    public void EditSeries_RuleChange_DiscardsOverrides()
    {
        var evt = DailyEvent(Day1);
        evt.CancelOccurrence(Utc(2026, 12, 16), Expander);
        evt.EditSeries(Details(Day1, Daily(interval: 2))).Should().Be(1);
    }

    [Fact]
    public void EndBefore_TrimsSeriesAndDropsLaterOverrides()
    {
        var evt = DailyEvent(Day1);
        evt.CancelOccurrence(Utc(2026, 12, 15), Expander);
        evt.CancelOccurrence(Utc(2026, 12, 18), Expander);
        evt.EndBefore(Utc(2026, 12, 17), Expander);

        evt.Recurrence!.Until.Should().Be(Utc(2026, 12, 17).AddTicks(-1));
        evt.Overrides.Should().ContainSingle().Which.OriginalStart.Should().Be(Utc(2026, 12, 15));
        evt.GetOccurrences(Week, Expander).Select(o => o.OriginalStart.Day).Should().Equal(14, 16);
    }

    [Fact]
    public void EndBefore_FirstOccurrence_Throws()
    {
        var evt = DailyEvent(Day1);
        FluentActions.Invoking(() => evt.EndBefore(Day1, Expander)).Should().Throw<InvalidRecurrenceException>();
    }

    [Fact]
    public void EndBefore_ReplacesCountWithUntil()
    {
        var evt = DailyEvent(Day1, count: 10);
        evt.EndBefore(Utc(2026, 12, 17), Expander);
        evt.Recurrence!.Count.Should().BeNull();
        evt.Recurrence.Until.Should().NotBeNull();
    }
}
