using TaskOrganizer.Domain.Common;

namespace TaskOrganizer.Domain.Notes;

/// <summary>Cálculo puro de posiciones con huecos.</summary>
public static class SortPositionCalculator
{
    /// <summary>Posición al final de una zona cuya última nota está en <paramref name="tail"/> (null = zona vacía).</summary>
    public static SortPosition After(SortPosition? tail) =>
        new(tail is { } t ? t.Value + SortPosition.Gap : SortPosition.Gap);

    /// <summary>
    /// Posición entre dos vecinas (cualquiera puede faltar). Devuelve null si no queda hueco
    /// y hay que renumerar la zona.
    /// </summary>
    public static SortPosition? Between(SortPosition? previous, SortPosition? next)
    {
        switch (previous, next)
        {
            case (null, null):
                return new SortPosition(SortPosition.Gap);
            case ({ } p, null):
                return new SortPosition(p.Value + SortPosition.Gap);
            case (null, { } n):
                return new SortPosition(n.Value - SortPosition.Gap);
            case ({ } p, { } n):
                if (p >= n)
                {
                    throw new InvalidNoteMoveException("Las notas vecinas no están en orden.");
                }

                var gap = n.Value - p.Value;
                return gap < 2 ? null : new SortPosition(p.Value + (gap / 2));
        }
    }

    /// <summary>Posiciones renumeradas, una por nota de la zona, en orden.</summary>
    public static IReadOnlyList<SortPosition> Rebalance(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var result = new SortPosition[count];
        for (var i = 0; i < count; i++)
        {
            result[i] = new SortPosition((i + 1) * SortPosition.Gap);
        }

        return result;
    }
}
