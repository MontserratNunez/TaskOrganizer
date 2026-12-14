namespace TaskOrganizer.Web.Services;

public sealed record Toast(Guid Id, string Message, string? ActionLabel);

/// <summary>
/// Avisos temporales con acción opcional ("Deshacer"). Permite diferir un borrado: <c>onExpired</c> solo se ejecuta
/// si el usuario no pulsa la acción. Vive mientras dura el circuito; si se cierra antes, no se ejecuta nada.
/// </summary>
public sealed class ToastService(TimeProvider timeProvider) : IDisposable
{
    public static readonly TimeSpan DefaultDuration = TimeSpan.FromSeconds(5);

    private readonly List<Entry> _entries = [];

    /// <summary>Cambió la lista de avisos.</summary>
    public event Action? Changed;

    /// <summary>Venció un aviso; el anfitrión debe llamar a <see cref="ExpireAsync"/> en su contexto de renderizado.</summary>
    public event Action<Guid>? Expired;

    public IReadOnlyList<Toast> Toasts => _entries.ConvertAll(e => e.Toast);

    public Guid Show(
        string message,
        string? actionLabel = null,
        Func<Task>? onAction = null,
        Func<Task>? onExpired = null,
        TimeSpan? duration = null)
    {
        var id = Guid.NewGuid();
        var timer = timeProvider.CreateTimer(
            _ => Expired?.Invoke(id), null, duration ?? DefaultDuration, Timeout.InfiniteTimeSpan);
        _entries.Add(new Entry(new Toast(id, message, actionLabel), onAction, onExpired, timer));
        Changed?.Invoke();
        return id;
    }

    /// <summary>El usuario pulsó la acción: se ejecuta y el aviso ya no vence.</summary>
    public Task RunActionAsync(Guid id) => Take(id)?.OnAction?.Invoke() ?? Task.CompletedTask;

    /// <summary>Venció o se cerró el aviso: la operación diferida pasa a ser definitiva.</summary>
    public Task ExpireAsync(Guid id) => Take(id)?.OnExpired?.Invoke() ?? Task.CompletedTask;

    public void Dispose()
    {
        foreach (var entry in _entries)
        {
            entry.Timer.Dispose();
        }

        _entries.Clear();
    }

    private Entry? Take(Guid id)
    {
        var entry = _entries.Find(e => e.Toast.Id == id);
        if (entry is null)
        {
            return null;
        }

        _entries.Remove(entry);
        entry.Timer.Dispose();
        Changed?.Invoke();
        return entry;
    }

    private sealed record Entry(Toast Toast, Func<Task>? OnAction, Func<Task>? OnExpired, ITimer Timer);
}
