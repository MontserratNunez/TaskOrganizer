using FluentValidation;
using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Application.Common;
using TaskOrganizer.Domain.Common;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Application.Notes;

/// <summary>Mueve una nota entre las vecinas indicadas. Cambia la prioridad si el grupo de destino es otro.</summary>
public sealed record MoveNoteCommand(Guid NoteId, PriorityLevel TargetPriority, Guid? PreviousNoteId, Guid? NextNoteId);

public sealed class MoveNoteValidator : AbstractValidator<MoveNoteCommand>
{
    public MoveNoteValidator()
    {
        RuleFor(x => x.NoteId).NotEmpty();
        RuleFor(x => x.TargetPriority).IsInEnum();
    }
}

public sealed class MoveNoteHandler(
    INoteWriter notes, IUnitOfWork unitOfWork, IClock clock, IValidator<MoveNoteCommand> validator)
{
    public async Task<NoteDto> HandleAsync(MoveNoteCommand command, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(command, cancellationToken);
        var note = await notes.GetRequiredAsync(command.NoteId, cancellationToken);
        var previous = command.PreviousNoteId is { } p ? await notes.GetRequiredAsync(p, cancellationToken) : null;
        var next = command.NextNoteId is { } n ? await notes.GetRequiredAsync(n, cancellationToken) : null;
        var now = clock.UtcNow;

        if (note.MoveTo(command.TargetPriority, previous, next, now) == MoveOutcome.NeedsRebalance)
        {
            // Sin hueco entre las vecinas: se renumera solo la zona de destino y se repite el movimiento.
            var zone = (await notes.GetZoneAsync(command.TargetPriority, note.Status, cancellationToken))
                .Where(x => x.Id != note.Id)
                .ToList();
            var positions = SortPositionCalculator.Rebalance(zone.Count);
            for (var i = 0; i < zone.Count; i++)
            {
                zone[i].Reposition(positions[i], now);
            }

            if (note.MoveTo(command.TargetPriority, previous, next, now) != MoveOutcome.Moved)
            {
                throw new InvalidNoteMoveException("No se pudo colocar la nota entre las vecinas indicadas.");
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return NoteDto.From(note);
    }
}
