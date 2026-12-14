using FluentAssertions;
using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Domain.Calendar.Recurrence;
using TaskOrganizer.Domain.Common;
using static TaskOrganizer.Domain.Tests.Calendar.TestData;

namespace TaskOrganizer.Domain.Tests.Calendar;

public class RecurrenceExpanderTests
{
    private static IReadOnlyList<DateTimeOffset> Expand(
        DateTimeOffset start, RecurrenceRule rule, DateRange range, string zone = "UTC", int hours = 1) =>
        Expander.GetOccurrenceStarts(start, TimeSpan.FromHours(hours), rule, TimeZoneInfo.FindSystemTimeZoneById(zone), range);

    [Fact]
    public void Daily_Interval2_SkipsDays()
    {
        var result = Expand(Utc(2026, 12, 1), Daily(interval: 2), Days(Utc(2026, 12, 1, 0), 7));
        result.Select(d => d.Day).Should().Equal(1, 3, 5, 7);
    }

    [Fact]
    public void Daily_RangeInTheFuture_OnlyReturnsOccurrencesInRange()
    {
        var result = Expand(Utc(2026, 1, 1), Daily(), Days(Utc(2026, 12, 14, 0), 7));
        result.Should().HaveCount(7);
        result[0].Should().Be(Utc(2026, 12, 14));
    }

    [Fact]
    public void Count_LimitsOccurrences()
    {
        var result = Expand(Utc(2026, 12, 1), Daily(count: 3), Days(Utc(2026, 12, 1, 0), 30));
        result.Should().HaveCount(3);
    }

    [Fact]
    public void Until_IsInclusive()
    {
        var result = Expand(Utc(2026, 12, 1), Daily(until: Utc(2026, 12, 3)), Days(Utc(2026, 12, 1, 0), 30));
        result.Select(d => d.Day).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void Weekly_WithoutDays_UsesStartWeekday()
    {
        var rule = new RecurrenceRule(RecurrenceFrequency.Weekly);
        var result = Expand(Utc(2026, 12, 16), rule, Days(Utc(2026, 12, 14, 0), 21));
        result.Select(d => d.Day).Should().Equal(16, 23, 30);
    }

    [Fact]
    public void Weekly_BiweeklyWithSeveralDays_FollowsWeekAnchoredAtStart()
    {
        var rule = new RecurrenceRule(
            RecurrenceFrequency.Weekly, 2, WeekDays.Monday | WeekDays.Wednesday | WeekDays.Friday);
        var result = Expand(Utc(2026, 12, 16), rule, Days(Utc(2026, 12, 14, 0), 20));
        result.Select(d => d.ToString("MM-dd", System.Globalization.CultureInfo.InvariantCulture))
            .Should().Equal("12-16", "12-18", "12-28", "12-30", "01-01");
    }

    [Fact]
    public void Monthly_Day31_ClampsToEndOfMonth()
    {
        var rule = new RecurrenceRule(RecurrenceFrequency.Monthly);
        var result = Expand(Utc(2026, 1, 31), rule, new DateRange(Utc(2026, 1, 1, 0), Utc(2026, 5, 1, 0)));
        result.Select(d => d.ToString("MM-dd", System.Globalization.CultureInfo.InvariantCulture))
            .Should().Equal("01-31", "02-28", "03-31", "04-30");
    }

    [Fact]
    public void Yearly_Feb29_FallsOnFeb28InNonLeapYears()
    {
        var rule = new RecurrenceRule(RecurrenceFrequency.Yearly);
        var result = Expand(Utc(2024, 2, 29), rule, new DateRange(Utc(2024, 1, 1, 0), Utc(2029, 1, 1, 0)));
        result.Select(d => d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)).Should().Equal(
            "2024-02-29", "2025-02-28", "2026-02-28", "2027-02-28", "2028-02-29");
    }

    [Fact]
    public void Daily_AcrossDaylightSaving_KeepsWallClockTime()
    {
        var madrid = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");
        var start = new DateTimeOffset(2026, 3, 27, 10, 0, 0, TimeSpan.FromHours(1));
        var result = Expand(start, Daily(), Days(start, 3), "Europe/Madrid");

        result.Select(d => d.Offset.Hours).Should().Equal(1, 1, 2, 2);
        result.Should().OnlyContain(d => TimeZoneInfo.ConvertTime(d, madrid).Hour == 10);
    }

    [Fact]
    public void Range_IncludesOccurrenceThatStartsBeforeAndOverlaps()
    {
        var result = Expand(Utc(2026, 12, 1, 23), Daily(), new DateRange(Utc(2026, 12, 2, 0), Utc(2026, 12, 3, 0)), hours: 3);
        result.Should().Contain(Utc(2026, 12, 1, 23));
    }

    [Fact]
    public void IsOccurrence_DistinguishesRealAndFakeStarts()
    {
        var zone = TimeZoneInfo.Utc;
        Expander.IsOccurrence(Utc(2026, 12, 1), Daily(interval: 2), zone, Utc(2026, 12, 3)).Should().BeTrue();
        Expander.IsOccurrence(Utc(2026, 12, 1), Daily(interval: 2), zone, Utc(2026, 12, 2)).Should().BeFalse();
        Expander.IsOccurrence(Utc(2026, 12, 1), Daily(count: 2), zone, Utc(2026, 12, 5)).Should().BeFalse();
    }

    [Fact]
    public void CountBefore_CountsStrictlyEarlierOccurrences() =>
        Expander.CountBefore(Utc(2026, 12, 1), Daily(), TimeZoneInfo.Utc, Utc(2026, 12, 5)).Should().Be(4);

    [Fact]
    public void Rule_Validation()
    {
        FluentActions.Invoking(() => new RecurrenceRule(RecurrenceFrequency.Daily, 0)).Should().Throw<InvalidRecurrenceException>();
        FluentActions.Invoking(() => new RecurrenceRule(RecurrenceFrequency.Daily, 1, WeekDays.Monday)).Should().Throw<InvalidRecurrenceException>();
        FluentActions.Invoking(() => new RecurrenceRule(RecurrenceFrequency.Daily, 1, WeekDays.None, Utc(2026, 1, 1), 3)).Should().Throw<InvalidRecurrenceException>();
        FluentActions.Invoking(() => new RecurrenceRule(RecurrenceFrequency.Daily, 1, WeekDays.None, null, 0)).Should().Throw<InvalidRecurrenceException>();
    }
}
