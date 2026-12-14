using FluentAssertions;
using TaskOrganizer.Domain.Common;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Domain.Tests.Notes;

public class NoteTitleAndPositionTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NoteTitle_Empty_Throws(string? value) =>
        FluentActions.Invoking(() => NoteTitle.Create(value)).Should().Throw<DomainException>();

    [Fact]
    public void NoteTitle_TooLong_Throws() =>
        FluentActions.Invoking(() => NoteTitle.Create(new string('a', 201))).Should().Throw<DomainException>();

    [Fact]
    public void NoteTitle_IsTrimmed_AndAcceptsMaxLength()
    {
        NoteTitle.Create("  hola ").Value.Should().Be("hola");
        NoteTitle.Create(new string('a', 200)).Value.Should().HaveLength(200);
    }

    [Fact]
    public void After_EmptyZone_StartsAtGap() =>
        SortPositionCalculator.After(null).Value.Should().Be(1024);

    [Fact]
    public void After_UsesTailPlusGap() =>
        SortPositionCalculator.After(new SortPosition(3000)).Value.Should().Be(4024);

    [Fact]
    public void Between_TwoNeighbours_ReturnsMidpoint() =>
        SortPositionCalculator.Between(new SortPosition(1000), new SortPosition(2000))!.Value.Value.Should().Be(1500);

    [Fact]
    public void Between_OnlyNext_GoesBefore() =>
        SortPositionCalculator.Between(null, new SortPosition(1024))!.Value.Value.Should().Be(0);

    [Fact]
    public void Between_OnlyPrevious_GoesAfter() =>
        SortPositionCalculator.Between(new SortPosition(1024), null)!.Value.Value.Should().Be(2048);

    [Fact]
    public void Between_NoGap_ReturnsNull() =>
        SortPositionCalculator.Between(new SortPosition(10), new SortPosition(11)).Should().BeNull();

    [Fact]
    public void Between_NeighboursOutOfOrder_Throws() =>
        FluentActions.Invoking(() => SortPositionCalculator.Between(new SortPosition(5), new SortPosition(5)))
            .Should().Throw<InvalidNoteMoveException>();

    [Fact]
    public void Rebalance_ReturnsSpacedPositions() =>
        SortPositionCalculator.Rebalance(3).Select(p => p.Value).Should().Equal(1024, 2048, 3072);
}
