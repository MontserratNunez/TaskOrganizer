using TaskOrganizer.Application.Abstractions;
using TaskOrganizer.Application.Common;

namespace TaskOrganizer.Application.Calendar;

/// <summary>Comprueba que las notas asociadas a un evento existen.</summary>
public sealed class NoteLinkChecker(INoteReader notes)
{
    public async Task EnsureExistAsync(IReadOnlyCollection<Guid>? noteIds, CancellationToken cancellationToken)
    {
        if (noteIds is not { Count: > 0 })
        {
            return;
        }

        var requested = noteIds.Distinct().ToList();
        var found = (await notes.GetSummariesAsync(requested, cancellationToken)).Select(n => n.Id).ToHashSet();
        var missing = requested.FirstOrDefault(id => !found.Contains(id));
        if (missing != Guid.Empty)
        {
            throw new NotFoundException("Nota", missing);
        }
    }
}
