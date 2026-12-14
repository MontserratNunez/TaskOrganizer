namespace TaskOrganizer.Application.Abstractions;

/// <summary>Confirma todos los cambios pendientes en una única transacción.</summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
