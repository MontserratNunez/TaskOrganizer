using TaskOrganizer.Domain.Calendar.Recurrence;
using TaskOrganizer.Domain.Common;

namespace TaskOrganizer.Domain.Calendar;

/// <summary>
/// Evento único o serie recurrente. Las repeticiones no se almacenan: se calculan con
/// <see cref="IRecurrenceExpander"/> y se cruzan con las <see cref="OccurrenceOverride"/>.
/// </summary>
public sealed class CalendarEvent
{
    public const int MaxTitleLength = 200;
    public const int MaxDescriptionLength = 5000;

    private readonly List<Guid> _linkedNoteIds = [];
    private readonly List<OccurrenceOverride> _overrides = [];
    private TimeZoneInfo? _timeZone;

    // Constructor para la persistencia (EF Core).
    private CalendarEvent()
    {
    }

    private CalendarEvent(Guid id, EventDetails details)
    {
        Id = id;
        Apply(details);
    }

    public Guid Id { get; }

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public DateTimeOffset Start { get; private set; }

    public DateTimeOffset End { get; private set; }

    public bool IsAllDay { get; private set; }

    public RecurrenceRule? Recurrence { get; private set; }

    public string TimeZoneId { get; private set; } = string.Empty;

    public IReadOnlyList<Guid> LinkedNoteIds => _linkedNoteIds;

    public IReadOnlyCollection<OccurrenceOverride> Overrides => _overrides;

    public TimeSpan Duration => End - Start;

    private TimeZoneInfo TimeZone => _timeZone ??= TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    public static CalendarEvent Create(EventDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        return new CalendarEvent(Guid.CreateVersion7(), details);
    }

    /// <summary>Número de excepciones que descartaría <see cref="EditSeries"/> (para el aviso previo).</summary>
    public int CountOverridesDiscardedByEditSeries(EventDetails details) =>
        ScheduleDiffers(Normalize(details, checkRecurrence: true)) ? _overrides.Count : 0;

    /// <summary>
    /// Edita el evento único o toda la serie. Si cambia el horario o la regla, las excepciones
    /// dejan de corresponder a repeticiones reales y se descartan; devuelve cuántas.
    /// </summary>
    public int EditSeries(EventDetails details)
    {
        var normalized = Normalize(details, checkRecurrence: true);
        var discarded = ScheduleDiffers(normalized) ? _overrides.Count : 0;
        if (discarded > 0)
        {
            _overrides.Clear();
        }

        Apply(normalized);
        PruneOverrides();
        return discarded;
    }

    /// <summary>Modifica solo una repetición (título, descripción, horario y notas; no cambia el día completo ni la regla).</summary>
    public void EditOccurrence(DateTimeOffset originalStart, EventDetails details, IRecurrenceExpander expander)
    {
        EnsureIsOccurrence(originalStart, expander);
        if (FindOverride(originalStart) is { IsCancelled: true })
        {
            throw new DomainException("La repetición está cancelada; restáurala antes de editarla.");
        }

        var d = Normalize(details, checkRecurrence: false);
        var candidate = new OccurrenceOverride(Id, originalStart)
        {
            Title = d.Title,
            Description = d.Description ?? string.Empty,
            Start = d.Start,
            End = d.End,
            LinkedNoteIds = d.NoteIds?.Distinct().ToList() ?? [.. _linkedNoteIds],
        };
        Store(NormalizeOverride(candidate));
    }

    /// <summary>Borra una sola repetición.</summary>
    public void CancelOccurrence(DateTimeOffset originalStart, IRecurrenceExpander expander)
    {
        EnsureIsOccurrence(originalStart, expander);
        Store(new OccurrenceOverride(Id, originalStart) { IsCancelled = true });
    }

    /// <summary>Elimina la excepción de una repetición ("Restablecer como la serie"). Devuelve false si no había.</summary>
    public bool RestoreOccurrence(DateTimeOffset originalStart) => _overrides.RemoveAll(o => o.OriginalStart == originalStart) > 0;

    /// <summary>Termina la serie justo antes de la repetición indicada (borra esa y las siguientes).</summary>
    public void EndBefore(DateTimeOffset originalStart, IRecurrenceExpander expander)
    {
        EnsureIsOccurrence(originalStart, expander);
        if (originalStart <= Start)
        {
            throw new InvalidRecurrenceException("No se puede terminar la serie antes de su primera repetición; bórrala entera.");
        }

        Recurrence = Recurrence!.WithEnd(originalStart.AddTicks(-1), null);
        _overrides.RemoveAll(o => o.OriginalStart >= originalStart);
    }

    /// <summary>Repeticiones que solapan con el rango, con excepciones aplicadas, ordenadas por inicio.</summary>
    public IReadOnlyList<EventOccurrence> GetOccurrences(DateRange range, IRecurrenceExpander expander)
    {
        ArgumentNullException.ThrowIfNull(expander);
        var result = new List<EventOccurrence>();

        if (Recurrence is null)
        {
            if (range.Overlaps(Start, End))
            {
                result.Add(Project(Start, null));
            }

            return result;
        }

        var seen = new HashSet<DateTimeOffset>();
        foreach (var original in expander.GetOccurrenceStarts(Start, Duration, Recurrence, TimeZone, range))
        {
            seen.Add(original);
            AddIfVisible(original);
        }

        // Excepciones movidas a este rango cuya repetición original queda fuera de él.
        foreach (var original in _overrides.Select(o => o.OriginalStart).Where(k => !seen.Contains(k)).ToList())
        {
            AddIfVisible(original);
        }

        result.Sort(static (a, b) => a.Start.CompareTo(b.Start));
        return result;

        void AddIfVisible(DateTimeOffset original)
        {
            var ov = FindOverride(original);
            if (ov is { IsCancelled: true })
            {
                return;
            }

            var occurrence = Project(original, ov);
            if (range.Overlaps(occurrence.Start, occurrence.End))
            {
                result.Add(occurrence);
            }
        }
    }

    /// <summary>Quita una nota eliminada de la serie y de las excepciones. Devuelve true si hubo cambios.</summary>
    public bool UnlinkNote(Guid noteId)
    {
        var changed = _linkedNoteIds.RemoveAll(id => id == noteId) > 0;
        foreach (var ov in _overrides.ToList())
        {
            if (ov.LinkedNoteIds is { } ids && ids.Contains(noteId))
            {
                ov.LinkedNoteIds = [.. ids.Where(id => id != noteId)];
                changed = true;
            }
        }

        PruneOverrides();
        return changed;
    }

    /// <summary>Repetición concreta con sus excepciones aplicadas. Falla si no es real o está cancelada.</summary>
    public EventOccurrence GetOccurrence(DateTimeOffset originalStart, IRecurrenceExpander expander)
    {
        if (Recurrence is null)
        {
            return Project(Start, null);
        }

        EnsureIsOccurrence(originalStart, expander);
        var ov = FindOverride(originalStart);
        return ov is { IsCancelled: true }
            ? throw new DomainException("La repetición está cancelada.")
            : Project(originalStart, ov);
    }

    /// <summary>Falla si <paramref name="originalStart"/> no es una repetición real de la serie.</summary>
    public void EnsureIsOccurrence(DateTimeOffset originalStart, IRecurrenceExpander expander)
    {
        ArgumentNullException.ThrowIfNull(expander);
        if (Recurrence is null)
        {
            throw new InvalidRecurrenceException("El evento no es recurrente.");
        }

        if (!expander.IsOccurrence(Start, Recurrence, TimeZone, originalStart))
        {
            throw new InvalidRecurrenceException("La fecha indicada no corresponde a una repetición de la serie.");
        }
    }

    internal void ImportOverride(OccurrenceOverride source) =>
        Store(NormalizeOverride(source.CopyFor(Id)));

    private OccurrenceOverride? FindOverride(DateTimeOffset originalStart) =>
        _overrides.Find(o => o.OriginalStart == originalStart);

    private static bool SameSet(IReadOnlyCollection<Guid> a, List<Guid> b) =>
        a.Count == b.Count && a.ToHashSet().SetEquals(b);

    private static EventDetails Normalize(EventDetails details, bool checkRecurrence)
    {
        ArgumentNullException.ThrowIfNull(details);

        var title = details.Title?.Trim();
        if (string.IsNullOrEmpty(title))
        {
            throw new DomainException("El título es obligatorio.");
        }

        if (title.Length > MaxTitleLength)
        {
            throw new DomainException($"El título no puede superar {MaxTitleLength} caracteres.");
        }

        var description = details.Description?.Trim();
        if (string.IsNullOrEmpty(description))
        {
            description = null;
        }
        else if (description.Length > MaxDescriptionLength)
        {
            throw new DomainException($"La descripción no puede superar {MaxDescriptionLength} caracteres.");
        }

        if (details.End <= details.Start)
        {
            throw new DomainException("El fin debe ser posterior al inicio.");
        }

        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(details.TimeZoneId);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException or ArgumentException)
        {
            throw new DomainException("Zona horaria no válida.");
        }

        if (checkRecurrence && details.Recurrence?.Until is { } until && until < details.Start)
        {
            throw new InvalidRecurrenceException("La fecha final de la repetición no puede ser anterior al inicio.");
        }

        return details with
        {
            Title = title,
            Description = description,
            NoteIds = details.NoteIds?.Distinct().ToList() ?? [],
        };
    }

    private bool ScheduleDiffers(EventDetails d) =>
        d.Start != Start
        || d.End - d.Start != Duration
        || d.IsAllDay != IsAllDay
        || d.TimeZoneId != TimeZoneId
        || d.Recurrence != Recurrence;

    private void Apply(EventDetails details)
    {
        var d = Normalize(details, checkRecurrence: true);
        Title = d.Title;
        Description = d.Description;
        Start = d.Start;
        End = d.End;
        IsAllDay = d.IsAllDay;
        Recurrence = d.Recurrence;
        TimeZoneId = d.TimeZoneId;
        _timeZone = null;
        _linkedNoteIds.Clear();
        _linkedNoteIds.AddRange(d.NoteIds!);
    }

    private void Store(OccurrenceOverride ov)
    {
        var existing = FindOverride(ov.OriginalStart);
        if (ov.IsEmpty)
        {
            if (existing is not null)
            {
                _overrides.Remove(existing);
            }
        }
        else if (existing is null)
        {
            _overrides.Add(ov);
        }
        else if (!ReferenceEquals(existing, ov))
        {
            existing.CopyValuesFrom(ov);
        }
    }

    private void PruneOverrides()
    {
        foreach (var ov in _overrides.ToList())
        {
            Store(NormalizeOverride(ov));
        }
    }

    /// <summary>Anula los campos de la excepción que coinciden con la serie (no se guardan excepciones vacías).</summary>
    private OccurrenceOverride NormalizeOverride(OccurrenceOverride ov)
    {
        if (ov.IsCancelled)
        {
            return ov;
        }

        var start = ov.Start ?? ov.OriginalStart;
        var end = ov.End ?? (start + Duration);
        var sameSchedule = start == ov.OriginalStart && end == ov.OriginalStart + Duration;

        var copy = ov.CopyFor(ov.EventId);
        copy.Title = ov.Title == Title ? null : ov.Title;
        copy.Description = ov.Description is { } d && d == (Description ?? string.Empty) ? null : ov.Description;
        copy.Start = sameSchedule ? null : start;
        copy.End = sameSchedule ? null : end;
        copy.LinkedNoteIds = ov.LinkedNoteIds is { } ids && SameSet(ids, _linkedNoteIds) ? null : ov.LinkedNoteIds;
        return copy;
    }

    private EventOccurrence Project(DateTimeOffset originalStart, OccurrenceOverride? ov)
    {
        var start = ov?.Start ?? originalStart;
        var end = ov?.End ?? (start + Duration);
        var description = ov?.Description is { } d ? (d.Length == 0 ? null : d) : Description;

        return new EventOccurrence(
            Id,
            originalStart,
            ov?.Title ?? Title,
            description,
            start,
            end,
            IsAllDay,
            Recurrence is not null,
            ov is { IsCancelled: false },
            ov?.LinkedNoteIds ?? _linkedNoteIds);
    }
}
