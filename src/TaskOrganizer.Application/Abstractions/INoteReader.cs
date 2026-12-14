using TaskOrganizer.Application.History;
using TaskOrganizer.Application.Notes;

namespace TaskOrganizer.Application.Abstractions;

/// <summary>Lecturas de notas (proyecciones a DTO, sin seguimiento de cambios).</summary>
public interface INoteReader
{
    Task<NotesBoardDto> GetBoardAsync(CancellationToken cancellationToken);

    Task<HistoryPageDto> GetHistoryAsync(HistoryQuery query, CancellationToken cancellationToken);

    /// <summary>Resumen de las notas existentes entre los ids indicados (las inexistentes no aparecen).</summary>
    Task<IReadOnlyList<NoteSummaryDto>> GetSummariesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
