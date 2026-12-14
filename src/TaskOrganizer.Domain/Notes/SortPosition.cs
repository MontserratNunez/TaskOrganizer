namespace TaskOrganizer.Domain.Notes;

/// <summary>Posición ordenable con huecos entre valores para mover una nota con un solo UPDATE.</summary>
public readonly record struct SortPosition(long Value) : IComparable<SortPosition>
{
    public const long Gap = 1024;

    public int CompareTo(SortPosition other) => Value.CompareTo(other.Value);

    public static bool operator <(SortPosition left, SortPosition right) => left.Value < right.Value;

    public static bool operator >(SortPosition left, SortPosition right) => left.Value > right.Value;

    public static bool operator <=(SortPosition left, SortPosition right) => left.Value <= right.Value;

    public static bool operator >=(SortPosition left, SortPosition right) => left.Value >= right.Value;
}
