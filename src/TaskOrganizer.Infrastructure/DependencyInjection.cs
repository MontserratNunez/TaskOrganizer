using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Infrastructure.Persistence;
using TaskOrganizer.Infrastructure.Repositories;

namespace TaskOrganizer.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "TaskOrganizer";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString(ConnectionStringName) ?? "Data Source=taskorganizer.db";
        services.AddDbContextPool<AppDbContext>(options => options
            .UseSqlite(connectionString)
            .AddInterceptors(new SqlitePragmaInterceptor()));

        services.AddSingleton<IClock>(_ => new SystemClock(configuration["App:TimeZoneId"]));
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<INoteReader, NoteReader>();
        services.AddScoped<INoteWriter, NoteWriter>();
        services.AddScoped<ICalendarEventReader, CalendarEventReader>();
        services.AddScoped<ICalendarEventWriter, CalendarEventWriter>();
        return services;
    }

    /// <summary>Aplica las migraciones pendientes (incluida la tabla FTS5). Llamar al arrancar.</summary>
    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        var scope = services.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
