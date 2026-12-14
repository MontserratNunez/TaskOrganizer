namespace TaskOrganizer.Domain.Calendar.Recurrence;

public enum RecurrenceEditScope
{
    /// <summary>Solo este evento.</summary>
    ThisOccurrence = 0,

    /// <summary>Este y los siguientes.</summary>
    ThisAndFollowing = 1,

    /// <summary>Toda la serie.</summary>
    EntireSeries = 2,
}
