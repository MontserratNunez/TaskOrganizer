using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Infrastructure.Persistence;

namespace TaskOrganizer.Infrastructure.Repositories;

/// <summary>SaveChanges de EF Core ejecuta todos los cambios pendientes en una única transacción.</summary>
internal sealed class EfUnitOfWork(AppDbContext db) : IUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken) =>
        await db.SaveChangesAsync(cancellationToken);
}
