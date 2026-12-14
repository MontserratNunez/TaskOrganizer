using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Web.Components.Board;

public sealed class NoteFormModel
{
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public PriorityLevel Priority { get; set; } = PriorityLevel.None;
}
