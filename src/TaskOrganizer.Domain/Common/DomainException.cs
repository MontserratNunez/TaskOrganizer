namespace TaskOrganizer.Domain.Common;

/// <summary>Violación de una regla de negocio del dominio.</summary>
public class DomainException(string message) : Exception(message);
