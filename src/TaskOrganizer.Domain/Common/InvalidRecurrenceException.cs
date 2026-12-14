namespace TaskOrganizer.Domain.Common;

/// <summary>Regla de recurrencia inválida o repetición que no pertenece a la serie.</summary>
public sealed class InvalidRecurrenceException(string message) : DomainException(message);
