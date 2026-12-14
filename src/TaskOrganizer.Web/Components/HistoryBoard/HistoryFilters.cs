using System.Globalization;
using Microsoft.AspNetCore.WebUtilities;
using TaskOrganizer.Application.History;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Web.Components.HistoryBoard;

/// <summary>Atajos de fecha del Historial.</summary>
public enum DatePreset
{
    Today,
    LastWeek,
    LastMonth,
    All,
}

/// <summary>
/// Filtros del Historial y su representación en la URL
/// (<c>?from=2026-12-01&amp;to=2026-12-14&amp;q=informe&amp;p=urgent,medium</c>).
/// Las fechas son días locales e inclusivos.
/// </summary>
public sealed record HistoryFilters
{
    public const int MaxSearchLength = 200;

    private const string DateFormat = "yyyy-MM-dd";

    public static readonly IReadOnlyList<PriorityLevel> AllPriorities =
        [PriorityLevel.Urgent, PriorityLevel.Medium, PriorityLevel.Low, PriorityLevel.None];

    public static readonly HistoryFilters Empty = new();

    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    /// <summary>Texto tal como lo escribe el usuario.</summary>
    public string Search { get; init; } = string.Empty;

    /// <summary>Grupos ocultos; vacío = se muestran todos.</summary>
    public IReadOnlySet<PriorityLevel> Hidden { get; init; } = new HashSet<PriorityLevel>();

    public bool IsEmpty => ToQueryString().Length == 0;

    public bool Shows(PriorityLevel priority) => !Hidden.Contains(priority);

    /// <summary>Muestra u oculta un grupo. Ocultar el último visible vuelve a mostrarlos todos.</summary>
    public HistoryFilters Toggle(PriorityLevel priority)
    {
        var hidden = new HashSet<PriorityLevel>(Hidden);
        if (!hidden.Remove(priority))
        {
            hidden.Add(priority);
        }

        if (hidden.Count == AllPriorities.Count)
        {
            hidden.Clear();
        }

        return this with { Hidden = hidden };
    }

    /// <summary>Cambia el inicio del rango; si queda después del fin, arrastra el fin.</summary>
    public HistoryFilters WithFrom(DateOnly? from) =>
        this with { From = from, To = from is not null && To < from ? from : To };

    /// <summary>Cambia el fin del rango; si queda antes del inicio, arrastra el inicio.</summary>
    public HistoryFilters WithTo(DateOnly? to) =>
        this with { To = to, From = to is not null && From > to ? to : From };

    public HistoryFilters WithPreset(DatePreset preset, DateOnly today) => preset switch
    {
        DatePreset.Today => this with { From = today, To = today },
        DatePreset.LastWeek => this with { From = today.AddDays(-6), To = today },
        DatePreset.LastMonth => this with { From = today.AddDays(-29), To = today },
        _ => this with { From = null, To = null },
    };

    public bool Matches(DatePreset preset, DateOnly today)
    {
        var expected = WithPreset(preset, today);
        return From == expected.From && To == expected.To;
    }

    /// <summary>Consulta con los días locales convertidos a instantes (fin exclusivo).</summary>
    public HistoryQuery ToQuery(TimeZoneInfo timeZone, string? cursor = null)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        return new HistoryQuery(
            Priorities: Hidden.Count == 0 ? null : AllPriorities.Where(Shows).ToList(),
            From: From is { } from ? StartOfDay(from, timeZone) : null,
            To: To is { } to ? StartOfDay(to.AddDays(1), timeZone) : null,
            Search: Search,
            Cursor: cursor);
    }

    /// <summary>Lee los filtros de la URL; lo que no se entiende se ignora.</summary>
    public static HistoryFilters FromUri(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        var query = QueryHelpers.ParseQuery(uri.Query);
        var from = ParseDate(query.TryGetValue("from", out var f) ? f.ToString() : null);
        var to = ParseDate(query.TryGetValue("to", out var t) ? t.ToString() : null);
        if (from > to)
        {
            (from, to) = (to, from);
        }

        var search = query.TryGetValue("q", out var q) ? q.ToString() : string.Empty;
        var filters = new HistoryFilters
        {
            From = from,
            To = to,
            Search = search.Length > MaxSearchLength ? search[..MaxSearchLength] : search,
        };

        if (!query.TryGetValue("p", out var p))
        {
            return filters;
        }

        var shown = p.ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(name => AllPriorities.Cast<PriorityLevel?>()
                .FirstOrDefault(x => string.Equals(x.ToString(), name, StringComparison.OrdinalIgnoreCase)))
            .OfType<PriorityLevel>()
            .ToHashSet();
        return shown.Count == 0
            ? filters
            : filters with { Hidden = AllPriorities.Where(x => !shown.Contains(x)).ToHashSet() };
    }

    /// <summary>Cadena de consulta (con <c>?</c>) o vacía si no hay filtros.</summary>
    public string ToQueryString()
    {
        var parts = new List<string>();
        if (From is { } from)
        {
            parts.Add($"from={from.ToString(DateFormat, CultureInfo.InvariantCulture)}");
        }

        if (To is { } to)
        {
            parts.Add($"to={to.ToString(DateFormat, CultureInfo.InvariantCulture)}");
        }

        if (!string.IsNullOrWhiteSpace(Search))
        {
            parts.Add($"q={Uri.EscapeDataString(Search.Trim())}");
        }

        if (Hidden.Count > 0)
        {
            var shown = AllPriorities.Where(Shows).Select(p => p.ToString().ToLowerInvariant());
            parts.Add($"p={string.Join(',', shown)}");
        }

        return parts.Count == 0 ? string.Empty : "?" + string.Join('&', parts);
    }

    /// <summary>Fecha del filtro; fuera de un rango razonable se ignora (evita desbordar al convertir).</summary>
    public static DateOnly? ParseDate(string? text) =>
        DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            && date.Year is >= 1900 and <= 9998
            ? date
            : null;

    private static DateTimeOffset StartOfDay(DateOnly day, TimeZoneInfo timeZone)
    {
        var local = day.ToDateTime(TimeOnly.MinValue);

        // En algunas zonas el cambio de horario salta la medianoche: el día empieza una hora después.
        if (timeZone.IsInvalidTime(local))
        {
            local = local.AddHours(1);
        }

        return new DateTimeOffset(local, timeZone.GetUtcOffset(local)).ToUniversalTime();
    }
}
