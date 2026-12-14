using TaskOrganizer.Application.Notes;
using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Application.History;

public sealed record HistoryQuery(
    IReadOnlyCollection<PriorityLevel>? Priorities = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    string? Search = null,
    string? Cursor = null,
    int PageSize = 50);

public sealed record HistoryGroupDto(PriorityLevel Priority, IReadOnlyList<NoteDto> Items);

/// <summary>Página de completadas agrupada por prioridad; cada grupo va de la más reciente a la más antigua.</summary>
public sealed record HistoryPageDto(IReadOnlyList<HistoryGroupDto> Groups, string? NextCursor);
