using TaskOrganizer.Application.Notes;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Web.Components.Board;

/// <summary>Destino de un movimiento expresado con las vecinas, como lo espera <c>MoveNote</c>.</summary>
public sealed record MoveTarget(PriorityLevel Priority, Guid? PreviousId, Guid? NextId);

/// <summary>Copia en pantalla del tablero, para aplicar los cambios de forma optimista.</summary>
public sealed class BoardState
{
    public static readonly IReadOnlyList<PriorityLevel> Priorities =
        [PriorityLevel.Urgent, PriorityLevel.Medium, PriorityLevel.Low, PriorityLevel.None];

    private readonly Dictionary<(PriorityLevel, NoteStatus), List<NoteDto>> _zones = [];

    private BoardState()
    {
        foreach (var priority in Priorities)
        {
            _zones[(priority, NoteStatus.Pending)] = [];
            _zones[(priority, NoteStatus.Postponed)] = [];
        }
    }

    public static BoardState From(NotesBoardDto board, IReadOnlySet<Guid> hidden)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(hidden);
        var state = new BoardState();
        foreach (var note in board.Groups.SelectMany(g => g.Active.Concat(g.Postponed)).Where(n => !hidden.Contains(n.Id)))
        {
            state._zones[(note.Priority, note.Status)].Add(note);
        }

        return state;
    }

    public IReadOnlyList<NoteDto> Zone(PriorityLevel priority, NoteStatus status) => _zones[(priority, status)];

    public NoteDto? Find(Guid id) => _zones.Values.SelectMany(z => z).FirstOrDefault(n => n.Id == id);

    public (Guid? PreviousId, Guid? NextId) Neighbours(Guid id)
    {
        if (Find(id) is not { } note)
        {
            return (null, null);
        }

        var zone = _zones[(note.Priority, note.Status)];
        var i = zone.FindIndex(n => n.Id == id);
        return (IdAt(zone, i - 1), IdAt(zone, i + 1));
    }

    /// <summary>Coloca la nota delante de <c>NextId</c> (o al final) en la zona de su mismo estado.</summary>
    public void Move(Guid id, MoveTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (Find(id) is not { } note)
        {
            return;
        }

        _zones[(note.Priority, note.Status)].Remove(note);
        var zone = _zones[(target.Priority, note.Status)];
        var index = target.NextId is { } next ? zone.FindIndex(n => n.Id == next) : -1;
        zone.Insert(index < 0 ? zone.Count : index, note with { Priority = target.Priority });
    }

    /// <summary>
    /// Alternativa por teclado al arrastre: arriba/abajo dentro de la zona; izquierda/derecha cambian a la
    /// prioridad más/menos urgente (al final de la zona). Null si no hay a dónde moverse.
    /// </summary>
    public MoveTarget? KeyboardTarget(Guid id, string key)
    {
        if (Find(id) is not { } note)
        {
            return null;
        }

        var zone = _zones[(note.Priority, note.Status)];
        var i = zone.FindIndex(n => n.Id == id);
        var group = Priorities.ToList().IndexOf(note.Priority);

        return key switch
        {
            "ArrowUp" when i > 0 => new MoveTarget(note.Priority, IdAt(zone, i - 2), zone[i - 1].Id),
            "ArrowDown" when i < zone.Count - 1 => new MoveTarget(note.Priority, zone[i + 1].Id, IdAt(zone, i + 2)),
            "ArrowLeft" when group > 0 => EndOf(Priorities[group - 1], note.Status),
            "ArrowRight" when group < Priorities.Count - 1 => EndOf(Priorities[group + 1], note.Status),
            _ => null,
        };
    }

    public void Remove(Guid id)
    {
        foreach (var zone in _zones.Values)
        {
            zone.RemoveAll(n => n.Id == id);
        }
    }

    /// <summary>Pospone o reanuda: la nota pasa al final de la otra zona de su grupo.</summary>
    public void TogglePostponed(Guid id)
    {
        if (Find(id) is not { } note)
        {
            return;
        }

        var status = note.Status == NoteStatus.Pending ? NoteStatus.Postponed : NoteStatus.Pending;
        Remove(id);
        _zones[(note.Priority, status)].Add(note with { Status = status });
    }

    private static Guid? IdAt(List<NoteDto> zone, int index) =>
        index >= 0 && index < zone.Count ? zone[index].Id : null;

    private MoveTarget EndOf(PriorityLevel priority, NoteStatus status) =>
        new(priority, _zones[(priority, status)].LastOrDefault()?.Id, null);
}
