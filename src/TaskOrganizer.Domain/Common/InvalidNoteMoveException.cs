namespace TaskOrganizer.Domain.Common;

/// <summary>Movimiento de nota no permitido (estado, grupo o zona de destino incorrectos).</summary>
public sealed class InvalidNoteMoveException(string message) : DomainException(message);
