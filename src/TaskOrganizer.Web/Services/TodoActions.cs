using TaskOrganizer.Application.Common;
using TaskOrganizer.Application.Notes;
using TaskOrganizer.Domain.Common;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Web.Services;

/// <summary>
/// Acciones del TODO, incluidas las que se pueden deshacer. Vive en el circuito (no en el componente), así
/// "Deshacer" y el borrado diferido siguen funcionando si el usuario cambia de sección.
/// </summary>
public sealed class TodoActions(UseCaseRunner runner, ToastService toasts)
{
    private readonly HashSet<Guid> _pendingDeletions = [];

    /// <summary>Cambió algo fuera de una acción del tablero (deshacer): hay que volver a leer.</summary>
    public event Action? Changed;

    /// <summary>Notas borradas en pantalla pero aún no en la base de datos.</summary>
    public IReadOnlySet<Guid> PendingDeletions => _pendingDeletions;

    public Task<NotesBoardDto> LoadAsync() =>
        runner.RunAsync<GetNotesBoardHandler, NotesBoardDto>(h => h.HandleAsync(CancellationToken.None));

    public Task CreateAsync(string title, string? description, PriorityLevel priority) =>
        runner.RunAsync<CreateNoteHandler, NoteDto>(
            h => h.HandleAsync(new CreateNoteCommand(title, description, priority), CancellationToken.None));

    public Task UpdateAsync(Guid id, string title, string? description, PriorityLevel priority) =>
        runner.RunAsync<UpdateNoteHandler, NoteDto>(
            h => h.HandleAsync(new UpdateNoteCommand(id, title, description, priority), CancellationToken.None));

    public Task MoveAsync(Guid id, PriorityLevel priority, Guid? previousId, Guid? nextId) =>
        runner.RunAsync<MoveNoteHandler, NoteDto>(
            h => h.HandleAsync(new MoveNoteCommand(id, priority, previousId, nextId), CancellationToken.None));

    public Task PostponeAsync(Guid id) =>
        runner.RunAsync<PostponeNoteHandler, NoteDto>(
            h => h.HandleAsync(new PostponeNoteCommand(id), CancellationToken.None));

    public Task ResumeAsync(Guid id) =>
        runner.RunAsync<ResumeNoteHandler, NoteDto>(h => h.HandleAsync(new ResumeNoteCommand(id), CancellationToken.None));

    /// <summary>Completa la nota y ofrece deshacer, devolviéndola a su sitio entre las mismas vecinas.</summary>
    public async Task CompleteAsync(NoteDto note, Guid? previousId, Guid? nextId)
    {
        ArgumentNullException.ThrowIfNull(note);
        await runner.RunAsync<CompleteNoteHandler>(
            h => h.HandleAsync(new CompleteNoteCommand(note.Id), CancellationToken.None));
        toasts.Show("Nota completada", "Deshacer", () => UndoCompleteAsync(note, previousId, nextId));
    }

    /// <summary>La nota desaparece ya, pero solo se borra cuando vence el aviso.</summary>
    public void Delete(NoteDto note)
    {
        ArgumentNullException.ThrowIfNull(note);
        _pendingDeletions.Add(note.Id);
        toasts.Show(
            "Nota borrada",
            "Deshacer",
            onAction: () =>
            {
                _pendingDeletions.Remove(note.Id);
                Changed?.Invoke();
                return Task.CompletedTask;
            },
            onExpired: () => CommitDeleteAsync(note.Id));
    }

    private async Task CommitDeleteAsync(Guid id)
    {
        try
        {
            await runner.RunAsync<DeleteNoteHandler>(h => h.HandleAsync(new DeleteNoteCommand(id), CancellationToken.None));
        }
        catch (NotFoundException)
        {
            // Ya no existe: no queda nada que borrar.
        }
        finally
        {
            _pendingDeletions.Remove(id);
        }
    }

    private async Task UndoCompleteAsync(NoteDto note, Guid? previousId, Guid? nextId)
    {
        try
        {
            await runner.RunAsync<ReopenNoteHandler, NoteDto>(
                h => h.HandleAsync(new ReopenNoteCommand(note.Id), CancellationToken.None));
            if (note.Status == NoteStatus.Postponed)
            {
                await PostponeAsync(note.Id);
            }

            if (previousId is not null || nextId is not null)
            {
                await MoveAsync(note.Id, note.Priority, previousId, nextId);
            }
        }
        catch (Exception ex) when (ex is DomainException or NotFoundException)
        {
            // Las vecinas cambiaron mientras tanto: la nota se queda al final de su grupo.
        }

        Changed?.Invoke();
    }
}
