using FluentAssertions;
using TaskOrganizer.Application.Notes;
using TaskOrganizer.Domain.Notes;
using TaskOrganizer.Web.Components.Board;

namespace TaskOrganizer.Web.Tests;

public sealed class BoardStateTests
{
    private static readonly NoteDto A = Note("a", PriorityLevel.Medium);
    private static readonly NoteDto B = Note("b", PriorityLevel.Medium);
    private static readonly NoteDto C = Note("c", PriorityLevel.Medium);
    private static readonly NoteDto P = Note("p", PriorityLevel.Medium, NoteStatus.Postponed);

    private static NoteDto Note(string title, PriorityLevel priority, NoteStatus status = NoteStatus.Pending) =>
        new(Guid.NewGuid(), title, null, priority, status, 0, default, null, null);

    private static BoardState State(params Guid[] hidden) =>
        BoardState.From(
            new NotesBoardDto([new BoardGroupDto(PriorityLevel.Medium, [A, B, C], [P])]),
            hidden.ToHashSet());

    private static IEnumerable<string> Titles(
        BoardState state, PriorityLevel priority = PriorityLevel.Medium, NoteStatus status = NoteStatus.Pending) =>
        state.Zone(priority, status).Select(n => n.Title);

    [Fact]
    public void From_HidesPendingDeletions() => Titles(State(B.Id)).Should().Equal("a", "c");

    [Fact]
    public void Neighbours_AreThoseOfTheSameZone()
    {
        State().Neighbours(B.Id).Should().Be(((Guid?)A.Id, (Guid?)C.Id));
        State().Neighbours(C.Id).Should().Be(((Guid?)B.Id, (Guid?)null));
    }

    [Theory]
    [InlineData("ArrowUp", "b,a,c")]
    [InlineData("ArrowDown", "a,c,b")]
    public void Keyboard_MovesWithinZone(string key, string expected)
    {
        var state = State();
        state.Move(B.Id, state.KeyboardTarget(B.Id, key)!);

        string.Join(',', Titles(state)).Should().Be(expected);
    }

    [Theory]
    [InlineData("ArrowLeft", PriorityLevel.Urgent)]
    [InlineData("ArrowRight", PriorityLevel.Low)]
    public void Keyboard_LeftAndRight_ChangePriority(string key, PriorityLevel expected)
    {
        var state = State();
        state.Move(B.Id, state.KeyboardTarget(B.Id, key)!);

        state.Find(B.Id)!.Priority.Should().Be(expected);
        Titles(state, expected).Should().Equal("b");
    }

    [Fact]
    public void Keyboard_AtTheEdges_DoesNothing()
    {
        var state = State();

        state.KeyboardTarget(A.Id, "ArrowUp").Should().BeNull();
        state.KeyboardTarget(C.Id, "ArrowDown").Should().BeNull();
        state.KeyboardTarget(P.Id, "ArrowUp").Should().BeNull("una pospuesta no sube a las activas");
        state.KeyboardTarget(A.Id, "Enter").Should().BeNull();
    }

    [Fact]
    public void TogglePostponed_SendsNoteToTheEndOfTheOtherZone()
    {
        var state = State();

        state.TogglePostponed(A.Id);
        Titles(state, status: NoteStatus.Postponed).Should().Equal("p", "a");

        state.TogglePostponed(P.Id);
        Titles(state).Should().Equal("b", "c", "p");
    }
}
