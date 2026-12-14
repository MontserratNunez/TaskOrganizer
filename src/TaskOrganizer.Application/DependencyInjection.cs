using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TaskOrganizer.Application.Calendar;
using TaskOrganizer.Application.Notes;
using TaskOrganizer.Domain.Calendar.Recurrence;
using TaskOrganizer.Domain.Calendar.Recurrence.Editing;

namespace TaskOrganizer.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Servicios de dominio puros (sin estado): una sola instancia.
        services.AddSingleton<IRecurrenceStrategy, DailyRecurrenceStrategy>();
        services.AddSingleton<IRecurrenceStrategy, WeeklyRecurrenceStrategy>();
        services.AddSingleton<IRecurrenceStrategy, MonthlyRecurrenceStrategy>();
        services.AddSingleton<IRecurrenceStrategy, YearlyRecurrenceStrategy>();
        services.AddSingleton<IRecurrenceExpander, RecurrenceExpander>();
        services.AddSingleton<SeriesSplitter>();
        services.AddSingleton<IRecurrenceEditStrategy, ThisOccurrenceEditStrategy>();
        services.AddSingleton<IRecurrenceEditStrategy, ThisAndFollowingEditStrategy>();
        services.AddSingleton<IRecurrenceEditStrategy, EntireSeriesEditStrategy>();
        services.AddSingleton<RecurrenceEditStrategies>();

        services.AddScoped<NoteRemovalService>();
        services.AddScoped<NoteLinkChecker>();

        services.AddValidatorsFromAssemblyContaining<CreateNoteValidator>(ServiceLifetime.Singleton);

        // Un manejador por caso de uso: se registran todas las clases *Handler.
        foreach (var type in typeof(DependencyInjection).Assembly.GetTypes()
                     .Where(t => t is { IsClass: true, IsAbstract: false } && t.Name.EndsWith("Handler", StringComparison.Ordinal)))
        {
            services.AddScoped(type);
        }

        return services;
    }
}
