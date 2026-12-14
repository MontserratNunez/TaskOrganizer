using Microsoft.Extensions.DependencyInjection;
using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.TestSupport;

namespace TaskOrganizer.Application.Tests;

/// <summary>Capa de aplicación real (registro de dependencias incluido) sobre repositorios en memoria.</summary>
internal sealed class TestApp : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public TestApp()
    {
        var services = new ServiceCollection()
            .AddApplication()
            .AddSingleton(Store)
            .AddSingleton<IClock>(Clock)
            .AddScoped<IUnitOfWork, InMemoryUnitOfWork>()
            .AddScoped<INoteReader, InMemoryNoteRepository>()
            .AddScoped<INoteWriter, InMemoryNoteRepository>()
            .AddScoped<ICalendarEventReader, InMemoryCalendarRepository>()
            .AddScoped<ICalendarEventWriter, InMemoryCalendarRepository>();
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        _scope = _provider.CreateScope();
    }

    public InMemoryStore Store { get; } = new();

    public FakeClock Clock { get; } = new();

    public T Get<T>()
        where T : notnull => _scope.ServiceProvider.GetRequiredService<T>();

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }
}
