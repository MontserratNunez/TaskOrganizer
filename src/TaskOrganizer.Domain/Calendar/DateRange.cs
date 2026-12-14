using TaskOrganizer.Domain.Common;

namespace TaskOrganizer.Domain.Calendar;

/// <summary>Rango semiabierto [Start, End).</summary>
public readonly record struct DateRange
{
    public DateRange(DateTimeOffset start, DateTimeOffset end)
    {
        if (end <= start)
        {
            throw new DomainException("El fin del rango debe ser posterior al inicio.");
        }

        Start = start;
        End = end;
    }

    public DateTimeOffset Start { get; }

    public DateTimeOffset End { get; }

    /// <summary>Indica si el intervalo [start, end) solapa con el rango.</summary>
    public bool Overlaps(DateTimeOffset start, DateTimeOffset end) => start < End && end > Start;
}
