namespace TaskOrganizer.Application.Common;

public sealed class NotFoundException(string entity, Guid id)
    : Exception($"{entity} {id} no encontrado.")
{
    public string Entity { get; } = entity;

    public Guid Id { get; } = id;
}
