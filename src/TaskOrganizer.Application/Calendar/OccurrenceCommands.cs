using FluentValidation;
using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Application.Common;
using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Domain.Calendar.Recurrence;
using TaskOrganizer.Domain.Calendar.Recurrence.Editing;

namespace TaskOrganizer.Application.Calendar;

/// <summary>Modifica solo una repetición. Los campos nulos se dejan como están.</summary>
public sealed record UpdateOccurrenceCommand(
    Guid EventId,
    DateTimeOffset OriginalStart,
    string? Title,
    string? Description,
    DateTimeOffset? Start,
    DateTimeOffset? End,
    IReadOnlyCollection<Guid>? NoteIds);

public sealed class UpdateOccurrenceValidator : AbstractValidator<UpdateOccurrenceCommand>
{
    public UpdateOccurrenceValidator()
    {
        RuleFor(x => x.EventId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MaximumLength(CalendarEvent.MaxTitleLength).When(x => x.Title is not null);
        RuleFor(x => x.Description).MaximumLength(CalendarEvent.MaxDescriptionLength);
    }
}

public sealed class UpdateOccurrenceHandler(
    ICalendarEventWriter events,
    NoteLinkChecker links,
    RecurrenceEditStrategies strategies,
    IRecurrenceExpander expander,
    IUnitOfWork unitOfWork,
    IValidator<UpdateOccurrenceCommand> validator)
{
    public async Task<OccurrenceDto> HandleAsync(UpdateOccurrenceCommand command, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(command, cancellationToken);
        await links.EnsureExistAsync(command.NoteIds, cancellationToken);
        var calendarEvent = await events.GetRequiredAsync(command.EventId, cancellationToken);
        var current = calendarEvent.GetOccurrence(command.OriginalStart, expander);

        var start = command.Start ?? current.Start;
        var end = command.End ?? (command.Start is null ? current.End : start + (current.End - current.Start));
        var details = new EventDetails(
            command.Title ?? current.Title,
            command.Description ?? current.Description,
            start,
            end,
            calendarEvent.IsAllDay,
            calendarEvent.Recurrence,
            calendarEvent.TimeZoneId,
            command.NoteIds ?? current.LinkedNoteIds);

        strategies.For(RecurrenceEditScope.ThisOccurrence).Edit(calendarEvent, command.OriginalStart, details);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return OccurrenceDto.From(calendarEvent.GetOccurrence(command.OriginalStart, expander));
    }
}

public sealed record CancelOccurrenceCommand(Guid EventId, DateTimeOffset OriginalStart);

public sealed class CancelOccurrenceHandler(
    ICalendarEventWriter events, RecurrenceEditStrategies strategies, IUnitOfWork unitOfWork)
{
    public async Task HandleAsync(CancelOccurrenceCommand command, CancellationToken cancellationToken)
    {
        var calendarEvent = await events.GetRequiredAsync(command.EventId, cancellationToken);
        strategies.For(RecurrenceEditScope.ThisOccurrence).Delete(calendarEvent, command.OriginalStart);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

public sealed record RestoreOccurrenceCommand(Guid EventId, DateTimeOffset OriginalStart);

/// <summary>"Restablecer como la serie": elimina la excepción de la repetición.</summary>
public sealed class RestoreOccurrenceHandler(
    ICalendarEventWriter events, IRecurrenceExpander expander, IUnitOfWork unitOfWork)
{
    public async Task<OccurrenceDto> HandleAsync(RestoreOccurrenceCommand command, CancellationToken cancellationToken)
    {
        var calendarEvent = await events.GetRequiredAsync(command.EventId, cancellationToken);
        calendarEvent.EnsureIsOccurrence(command.OriginalStart, expander);
        calendarEvent.RestoreOccurrence(command.OriginalStart);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return OccurrenceDto.From(calendarEvent.GetOccurrence(command.OriginalStart, expander));
    }
}

/// <summary>"Este y los siguientes": divide la serie en el punto indicado.</summary>
public sealed record UpdateFromOccurrenceCommand(Guid EventId, DateTimeOffset OriginalStart, EventInput Input);

public sealed class UpdateFromOccurrenceValidator : AbstractValidator<UpdateFromOccurrenceCommand>
{
    public UpdateFromOccurrenceValidator()
    {
        RuleFor(x => x.EventId).NotEmpty();
        RuleFor(x => x.Input).NotNull().SetValidator(new EventInputValidator());
    }
}

public sealed class UpdateFromOccurrenceHandler(
    ICalendarEventWriter events,
    NoteLinkChecker links,
    RecurrenceEditStrategies strategies,
    IUnitOfWork unitOfWork,
    IClock clock,
    IValidator<UpdateFromOccurrenceCommand> validator)
{
    /// <returns>La serie nueva, o la original si la repetición era la primera (se editó la serie entera).</returns>
    public async Task<EventDto> HandleAsync(UpdateFromOccurrenceCommand command, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(command, cancellationToken);
        await links.EnsureExistAsync(command.Input.NoteIds, cancellationToken);
        var calendarEvent = await events.GetRequiredAsync(command.EventId, cancellationToken);

        var result = strategies.For(RecurrenceEditScope.ThisAndFollowing)
            .Edit(calendarEvent, command.OriginalStart, command.Input.ToDetails(clock.TimeZoneId));
        if (result.Created is not null)
        {
            events.Add(result.Created);
        }

        // Una sola confirmación: serie original recortada y serie nueva se guardan en la misma transacción.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return EventDto.From(result.Created ?? result.Original);
    }
}

public sealed record EndSeriesFromOccurrenceCommand(Guid EventId, DateTimeOffset OriginalStart);

/// <summary>Borrar "Este y los siguientes": la serie termina justo antes de la repetición.</summary>
public sealed class EndSeriesFromOccurrenceHandler(
    ICalendarEventWriter events, RecurrenceEditStrategies strategies, IUnitOfWork unitOfWork)
{
    public async Task HandleAsync(EndSeriesFromOccurrenceCommand command, CancellationToken cancellationToken)
    {
        var calendarEvent = await events.GetRequiredAsync(command.EventId, cancellationToken);
        var result = strategies.For(RecurrenceEditScope.ThisAndFollowing).Delete(calendarEvent, command.OriginalStart);
        if (result.OriginalDeleted)
        {
            events.Remove(calendarEvent);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

public sealed record PreviewRecurrenceEditCommand(
    Guid EventId, DateTimeOffset OriginalStart, RecurrenceEditScope Scope, EventInput Input);

/// <summary>Cuántas excepciones se descartarían con la edición (para el aviso previo). No modifica nada.</summary>
public sealed class PreviewRecurrenceEditHandler(
    ICalendarEventWriter events, RecurrenceEditStrategies strategies, IClock clock)
{
    public async Task<int> HandleAsync(PreviewRecurrenceEditCommand command, CancellationToken cancellationToken)
    {
        var calendarEvent = await events.GetRequiredAsync(command.EventId, cancellationToken);
        return strategies.For(command.Scope)
            .PreviewDiscardedOverrides(calendarEvent, command.OriginalStart, command.Input.ToDetails(clock.TimeZoneId));
    }
}
