using FluentValidation;
using TaskOrganizer.Domain.Calendar;
using TaskOrganizer.Domain.Calendar.Recurrence;

namespace TaskOrganizer.Application.Calendar;

public sealed class EventInputValidator : AbstractValidator<EventInput>
{
    public EventInputValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(CalendarEvent.MaxTitleLength);
        RuleFor(x => x.Description).MaximumLength(CalendarEvent.MaxDescriptionLength);
        RuleFor(x => x.End).GreaterThan(x => x.Start).WithMessage("El fin debe ser posterior al inicio.");
        When(x => x.Recurrence is not null, () =>
        {
            RuleFor(x => x.Recurrence!.Interval).GreaterThanOrEqualTo(1);
            RuleFor(x => x.Recurrence!.Count).GreaterThanOrEqualTo(1).When(x => x.Recurrence!.Count is not null);
            RuleFor(x => x.Recurrence!)
                .Must(r => r.Until is null || r.Count is null)
                .WithMessage("Indica la fecha final o el número de repeticiones, no ambos.");
            RuleFor(x => x.Recurrence!)
                .Must(r => r.DaysOfWeek == WeekDays.None || r.Frequency == RecurrenceFrequency.Weekly)
                .WithMessage("Los días de la semana solo aplican a la repetición semanal.");
            RuleFor(x => x.Recurrence!.Until!.Value)
                .GreaterThanOrEqualTo(x => x.Start)
                .When(x => x.Recurrence!.Until is not null)
                .WithMessage("La fecha final no puede ser anterior al inicio.");
        });
    }
}
