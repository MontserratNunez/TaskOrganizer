using FluentAssertions;
using TaskOrganizer.Domain.Notes;
using TaskOrganizer.Web.Components.HistoryBoard;

namespace TaskOrganizer.Web.Tests;

public sealed class HistoryFiltersTests
{
    private static readonly DateOnly Today = new(2026, 12, 14);

    private static HistoryFilters Parse(string query) => HistoryFilters.FromUri(new Uri($"http://localhost/history{query}"));

    [Fact]
    public void Url_RoundTripsAllFilters()
    {
        const string query = "?from=2026-12-01&to=2026-12-14&q=informe%20final&p=urgent,medium";

        var filters = Parse(query);

        filters.Search.Should().Be("informe final");
        filters.Hidden.Should().BeEquivalentTo([PriorityLevel.Low, PriorityLevel.None]);
        filters.ToQueryString().Should().Be(query);
    }

    [Fact]
    public void Url_IgnoresWhatItCannotUnderstand()
    {
        var filters = Parse("?from=ayer&to=9999-12-31&p=alta,,7");

        filters.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void Url_SwapsAnInvertedRange()
    {
        var filters = Parse("?from=2026-12-14&to=2026-12-01");

        filters.From.Should().Be(new DateOnly(2026, 12, 1));
        filters.To.Should().Be(new DateOnly(2026, 12, 14));
    }

    [Theory]
    [InlineData(DatePreset.Today, "?from=2026-12-14&to=2026-12-14")]
    [InlineData(DatePreset.LastWeek, "?from=2026-12-08&to=2026-12-14")]
    [InlineData(DatePreset.LastMonth, "?from=2026-11-15&to=2026-12-14")]
    [InlineData(DatePreset.All, "")]
    public void Presets_SetTheRange(DatePreset preset, string expected)
    {
        var filters = HistoryFilters.Empty.WithPreset(preset, Today);

        filters.ToQueryString().Should().Be(expected);
        filters.Matches(preset, Today).Should().BeTrue();
    }

    [Fact]
    public void Range_NeverEndsBeforeItStarts()
    {
        var filters = HistoryFilters.Empty.WithTo(Today).WithFrom(Today.AddDays(3));

        filters.To.Should().Be(Today.AddDays(3));
        filters.WithTo(Today).From.Should().Be(Today);
    }

    [Fact]
    public void Toggle_HidingTheLastGroupShowsAllAgain()
    {
        var filters = HistoryFilters.Empty
            .Toggle(PriorityLevel.Urgent)
            .Toggle(PriorityLevel.Medium)
            .Toggle(PriorityLevel.Low);
        filters.ToQueryString().Should().Be("?p=none");

        filters.Toggle(PriorityLevel.None).IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void Query_UsesLocalDays_WithExclusiveEnd()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("t", TimeSpan.FromHours(-4), "t", "t");

        var query = Parse("?from=2026-12-14&to=2026-12-14").ToQuery(zone);

        query.From.Should().Be(new DateTimeOffset(2026, 12, 14, 4, 0, 0, TimeSpan.Zero));
        query.To.Should().Be(new DateTimeOffset(2026, 12, 15, 4, 0, 0, TimeSpan.Zero));
        query.Priorities.Should().BeNull();
    }
}
