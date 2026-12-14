namespace TaskOrganizer.Web.Services;

/// <summary>
/// Ejecuta cada caso de uso en su propio ámbito: en Blazor Server el ámbito dura todo el circuito y un
/// DbContext compartido acumularía entidades obsoletas.
/// </summary>
public sealed class UseCaseRunner(IServiceScopeFactory scopes)
{
    public async Task<TResult> RunAsync<THandler, TResult>(Func<THandler, Task<TResult>> operation)
        where THandler : notnull
    {
        ArgumentNullException.ThrowIfNull(operation);
        await using var scope = scopes.CreateAsyncScope();
        return await operation(scope.ServiceProvider.GetRequiredService<THandler>());
    }

    public async Task RunAsync<THandler>(Func<THandler, Task> operation)
        where THandler : notnull
    {
        ArgumentNullException.ThrowIfNull(operation);
        await using var scope = scopes.CreateAsyncScope();
        await operation(scope.ServiceProvider.GetRequiredService<THandler>());
    }
}
