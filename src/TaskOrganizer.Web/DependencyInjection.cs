using TaskOrganizer.Web.Services;

namespace TaskOrganizer.Web;

public static class DependencyInjection
{
    public static IServiceCollection AddWebUi(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ToastService>();
        services.AddSingleton<UseCaseRunner>();
        services.AddScoped<TodoActions>();
        services.AddScoped<HistoryActions>();
        return services;
    }
}
