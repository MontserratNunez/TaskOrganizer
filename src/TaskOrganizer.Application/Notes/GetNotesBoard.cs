using TaskOrganizer.Application.Abstractions;

namespace TaskOrganizer.Application.Notes;

public sealed class GetNotesBoardHandler(INoteReader reader)
{
    public Task<NotesBoardDto> HandleAsync(CancellationToken cancellationToken) => reader.GetBoardAsync(cancellationToken);
}
