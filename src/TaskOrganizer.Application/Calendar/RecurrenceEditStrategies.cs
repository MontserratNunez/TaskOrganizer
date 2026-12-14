using TaskOrganizer.Domain.Calendar.Recurrence;
using TaskOrganizer.Domain.Calendar.Recurrence.Editing;

namespace TaskOrganizer.Application.Calendar;

/// <summary>Selecciona la estrategia de edición según el alcance (abierto a nuevas estrategias).</summary>
public sealed class RecurrenceEditStrategies(IEnumerable<IRecurrenceEditStrategy> strategies)
{
    private readonly Dictionary<RecurrenceEditScope, IRecurrenceEditStrategy> _byScope = strategies.ToDictionary(s => s.Scope);

    public IRecurrenceEditStrategy For(RecurrenceEditScope scope) =>
        _byScope.TryGetValue(scope, out var strategy)
            ? strategy
            : throw new ArgumentOutOfRangeException(nameof(scope), scope, "Alcance de edición no soportado.");
}
