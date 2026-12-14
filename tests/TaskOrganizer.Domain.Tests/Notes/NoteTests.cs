using FluentAssertions;
using TaskOrganizer.Domain.Common;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Domain.Tests.Notes;

public class NoteTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Now.AddHours(1);

    private static Note NewNote(PriorityLevel priority = PriorityLevel.Medium, long? tail = null) =>
        Note.Create(NoteTitle.Create("Tarea"), "desc", priority, tail is { } t ? new SortPosition(t) : null, Now);

    private static Note Placed(PriorityLevel priority, long position, bool postponed = false)
    {
        var n = NewNote(priority);
        if (postponed)
        {
            n.Postpone(null, Now);
        }

        n.Reposition(new SortPosition(position), Now);
        return n;
    }

    [Fact]
    public void Create_SetsDefaults()
    {
        var n = NewNote(tail: 2048);
        n.Status.Should().Be(NoteStatus.Pending);
        n.SortPosition.Value.Should().Be(3072);
        n.CreatedAt.Should().Be(Now);
        n.CompletedAt.Should().BeNull();
        n.Id.Should().NotBeEmpty();
    }

    [Fact]
    public void Create_DescriptionTooLong_Throws() =>
        FluentActions.Invoking(() => Note.Create(NoteTitle.Create("x"), new string('a', 5001), PriorityLevel.None, null, Now))
            .Should().Throw<DomainException>();

    [Fact]
    public void Create_BlankDescription_BecomesNull() =>
        Note.Create(NoteTitle.Create("x"), "  ", PriorityLevel.None, null, Now).Description.Should().BeNull();

    [Fact]
    public void Create_InvalidPriority_Throws() =>
        FluentActions.Invoking(() => Note.Create(NoteTitle.Create("x"), null, (PriorityLevel)99, null, Now))
            .Should().Throw<DomainException>();

    [Fact]
    public void Postpone_GoesToEndOfPostponedZone()
    {
        var n = NewNote();
        n.Postpone(new SortPosition(5000), Later);
        n.Status.Should().Be(NoteStatus.Postponed);
        n.PostponedAt.Should().Be(Later);
        n.SortPosition.Value.Should().Be(6024);
    }

    [Fact]
    public void Postpone_WhenAlreadyPostponed_Throws()
    {
        var n = NewNote();
        n.Postpone(null, Now);
        FluentActions.Invoking(() => n.Postpone(null, Now)).Should().Throw<DomainException>();
    }

    [Fact]
    public void Resume_GoesToEndOfActiveZone_AndClearsPostponedAt()
    {
        var n = NewNote();
        n.Postpone(null, Now);
        n.Resume(new SortPosition(2048), Later);
        n.Status.Should().Be(NoteStatus.Pending);
        n.PostponedAt.Should().BeNull();
        n.SortPosition.Value.Should().Be(3072);
    }

    [Fact]
    public void Resume_WhenPending_Throws() =>
        FluentActions.Invoking(() => NewNote().Resume(null, Now)).Should().Throw<DomainException>();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Complete_FromPendingOrPostponed_SetsCompletedAt(bool postponed)
    {
        var n = NewNote();
        if (postponed)
        {
            n.Postpone(null, Now);
        }

        n.Complete(Later);
        n.Status.Should().Be(NoteStatus.Completed);
        n.CompletedAt.Should().Be(Later);
        n.PostponedAt.Should().BeNull();
    }

    [Fact]
    public void Complete_Twice_Throws()
    {
        var n = NewNote();
        n.Complete(Now);
        FluentActions.Invoking(() => n.Complete(Now)).Should().Throw<DomainException>();
    }

    [Fact]
    public void Reopen_GoesToEndOfActiveZone_AndClearsCompletedAt()
    {
        var n = NewNote();
        n.Complete(Now);
        n.Reopen(new SortPosition(4096), Later);
        n.Status.Should().Be(NoteStatus.Pending);
        n.CompletedAt.Should().BeNull();
        n.SortPosition.Value.Should().Be(5120);
    }

    [Fact]
    public void Reopen_WhenNotCompleted_Throws() =>
        FluentActions.Invoking(() => NewNote().Reopen(null, Now)).Should().Throw<DomainException>();

    [Fact]
    public void MoveTo_WithinGroup_UsesMidpoint()
    {
        var a = Placed(PriorityLevel.Medium, 1000);
        var b = Placed(PriorityLevel.Medium, 2000);
        var moving = Placed(PriorityLevel.Medium, 9000);

        moving.MoveTo(PriorityLevel.Medium, a, b, Later).Should().Be(MoveOutcome.Moved);
        moving.SortPosition.Value.Should().Be(1500);
        moving.UpdatedAt.Should().Be(Later);
    }

    [Fact]
    public void MoveTo_OtherGroup_ChangesPriority()
    {
        var urgent = Placed(PriorityLevel.Urgent, 1024);
        var moving = Placed(PriorityLevel.Low, 1024);

        moving.MoveTo(PriorityLevel.Urgent, urgent, null, Now);
        moving.Priority.Should().Be(PriorityLevel.Urgent);
        moving.SortPosition.Value.Should().Be(2048);
    }

    [Fact]
    public void MoveTo_EmptyGroup_UsesFirstPosition()
    {
        var moving = Placed(PriorityLevel.Low, 5000);
        moving.MoveTo(PriorityLevel.Urgent, null, null, Now);
        moving.SortPosition.Value.Should().Be(1024);
    }

    [Fact]
    public void MoveTo_NoGap_ReturnsNeedsRebalance_WithoutChanges()
    {
        var a = Placed(PriorityLevel.Medium, 10);
        var b = Placed(PriorityLevel.Medium, 11);
        var moving = Placed(PriorityLevel.Low, 500);

        moving.MoveTo(PriorityLevel.Medium, a, b, Later).Should().Be(MoveOutcome.NeedsRebalance);
        moving.Priority.Should().Be(PriorityLevel.Low);
        moving.SortPosition.Value.Should().Be(500);
    }

    [Fact]
    public void MoveTo_ActiveNoteBetweenPostponed_Throws()
    {
        var postponed = Placed(PriorityLevel.Medium, 1000, postponed: true);
        var moving = Placed(PriorityLevel.Medium, 5000);
        FluentActions.Invoking(() => moving.MoveTo(PriorityLevel.Medium, postponed, null, Now))
            .Should().Throw<InvalidNoteMoveException>();
    }

    [Fact]
    public void MoveTo_PostponedNoteIntoActiveZone_Throws()
    {
        var active = Placed(PriorityLevel.Medium, 1000);
        var moving = Placed(PriorityLevel.Medium, 5000, postponed: true);
        FluentActions.Invoking(() => moving.MoveTo(PriorityLevel.Medium, active, null, Now))
            .Should().Throw<InvalidNoteMoveException>();
    }

    [Fact]
    public void MoveTo_PostponedNote_ToOtherGroupPostponedZone_KeepsStatus()
    {
        var target = Placed(PriorityLevel.Urgent, 1000, postponed: true);
        var moving = Placed(PriorityLevel.Low, 5000, postponed: true);

        moving.MoveTo(PriorityLevel.Urgent, target, null, Now);
        moving.Priority.Should().Be(PriorityLevel.Urgent);
        moving.Status.Should().Be(NoteStatus.Postponed);
    }

    [Fact]
    public void MoveTo_NeighbourFromOtherGroup_Throws()
    {
        var other = Placed(PriorityLevel.Low, 1000);
        var moving = Placed(PriorityLevel.Medium, 5000);
        FluentActions.Invoking(() => moving.MoveTo(PriorityLevel.Medium, other, null, Now))
            .Should().Throw<InvalidNoteMoveException>();
    }

    [Fact]
    public void MoveTo_ItselfAsNeighbour_Throws()
    {
        var moving = Placed(PriorityLevel.Medium, 5000);
        FluentActions.Invoking(() => moving.MoveTo(PriorityLevel.Medium, moving, null, Now))
            .Should().Throw<InvalidNoteMoveException>();
    }

    [Fact]
    public void MoveTo_Completed_Throws()
    {
        var n = NewNote();
        n.Complete(Now);
        FluentActions.Invoking(() => n.MoveTo(PriorityLevel.Low, null, null, Now))
            .Should().Throw<InvalidNoteMoveException>();
    }

    [Fact]
    public void ChangePriority_MovesToEndOfTargetZone()
    {
        var n = NewNote(PriorityLevel.Medium);
        n.ChangePriority(PriorityLevel.Urgent, new SortPosition(2048), Later);
        n.Priority.Should().Be(PriorityLevel.Urgent);
        n.SortPosition.Value.Should().Be(3072);
    }

    [Fact]
    public void ChangePriority_SamePriority_KeepsPosition()
    {
        var n = NewNote(PriorityLevel.Medium, tail: 1024);
        var before = n.SortPosition;
        n.ChangePriority(PriorityLevel.Medium, new SortPosition(9999), Later);
        n.SortPosition.Should().Be(before);
    }

    [Fact]
    public void RenameAndChangeDescription_UpdateFields()
    {
        var n = NewNote();
        n.Rename(NoteTitle.Create("Nuevo"), Later);
        n.ChangeDescription(null, Later);
        n.Title.Value.Should().Be("Nuevo");
        n.Description.Should().BeNull();
        n.UpdatedAt.Should().Be(Later);
    }
}
