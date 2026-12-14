using TaskOrganizer.Application.History;
using TaskOrganizer.Application.Notes;

namespace TaskOrganizer.Web.Services;

/// <summary>Acciones del Historial.</summary>
public sealed class HistoryActions(UseCaseRunner runner)
{
    public Task<HistoryPageDto> LoadAsync(HistoryQuery query, CancellationToken cancellationToken) =>
        runner.RunAsync<GetHistoryHandler, HistoryPageDto>(h => h.HandleAsync(query, cancellationToken));

    public Task ReopenAsync(Guid id) =>
        runner.RunAsync<ReopenNoteHandler, NoteDto>(h => h.HandleAsync(new ReopenNoteCommand(id), CancellationToken.None));

    public Task DeletePermanentlyAsync(Guid id) =>
        runner.RunAsync<DeleteNotePermanentlyHandler>(
            h => h.HandleAsync(new DeleteNotePermanentlyCommand(id), CancellationToken.None));
}
