using FluentValidation;
using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Application.Common;
using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Domain.Calendar.Recurrence;

namespace TaskOrganizer.Application.Calendar;

public sealed record CreateEventCommand(EventInput Input);

public sealed class CreateEventValidator : AbstractValidator<CreateEventCommand>
{
    public CreateEventValidator() => RuleFor(x => x.Input).NotNull().SetValidator(new EventInputValidator());
}

public sealed class CreateEventHandler(
    ICalendarEventWriter events,
    NoteLinkChecker links,
    IUnitOfWork unitOfWork,
    IClock clock,
    IValidator<CreateEventCommand> validator)
{
    public async Task<EventDto> HandleAsync(CreateEventCommand command, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(command, cancellationToken);
        await links.EnsureExistAsync(command.Input.NoteIds, cancellationToken);
        var calendarEvent = CalendarEvent.Create(command.Input.ToDetails(clock.TimeZoneId));
        events.Add(calendarEvent);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return EventDto.From(calendarEvent);
    }
}

/// <summary>Edita un evento único o toda la serie.</summary>
public sealed record UpdateEventCommand(Guid Id, EventInput Input);

public sealed class UpdateEventValidator : AbstractValidator<UpdateEventCommand>
{
    public UpdateEventValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Input).NotNull().SetValidator(new EventInputValidator());
    }
}

public sealed class UpdateEventHandler(
    ICalendarEventWriter events,
    NoteLinkChecker links,
    RecurrenceEditStrategies strategies,
    IUnitOfWork unitOfWork,
    IClock clock,
    IValidator<UpdateEventCommand> validator)
{
    public async Task<EventDto> HandleAsync(UpdateEventCommand command, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(command, cancellationToken);
        await links.EnsureExistAsync(command.Input.NoteIds, cancellationToken);
        var calendarEvent = await events.GetRequiredAsync(command.Id, cancellationToken);
        strategies.For(RecurrenceEditScope.EntireSeries)
            .Edit(calendarEvent, calendarEvent.Start, command.Input.ToDetails(clock.TimeZoneId));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return EventDto.From(calendarEvent);
    }
}

public sealed record DeleteEventCommand(Guid Id);

/// <summary>Borra el evento único o la serie completa (con sus excepciones).</summary>
public sealed class DeleteEventHandler(ICalendarEventWriter events, IUnitOfWork unitOfWork)
{
    public async Task HandleAsync(DeleteEventCommand command, CancellationToken cancellationToken)
    {
        var calendarEvent = await events.GetRequiredAsync(command.Id, cancellationToken);
        events.Remove(calendarEvent);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
