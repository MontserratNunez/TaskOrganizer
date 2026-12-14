namespace TaskOrganizer.Domain.Calendar.Recurrence.Editing;

/// <summary>Resultado de editar o borrar con un alcance. Todo debe persistirse en una única transacción.</summary>
/// <param name="Original">Evento original (ya modificado). Si <paramref name="OriginalDeleted"/>, hay que borrarlo.</param>
/// <param name="Created">Serie nueva creada por "Este y los siguientes", si la hubo.</param>
/// <param name="OriginalDeleted">La serie original debe borrarse (con sus excepciones).</param>
/// <param name="DiscardedOverrides">Excepciones descartadas.</param>
public sealed record RecurrenceEditResult(
    CalendarEvent Original,
    CalendarEvent? Created,
    bool OriginalDeleted,
    int DiscardedOverrides);
