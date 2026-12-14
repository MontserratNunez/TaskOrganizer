namespace TaskOrganizer.Domain.Notes;

public enum MoveOutcome
{
    /// <summary>La nota se colocó en su nueva posición.</summary>
    Moved = 0,

    /// <summary>No queda hueco entre las vecinas: hay que renumerar la zona y repetir el movimiento. La nota no se modificó.</summary>
    NeedsRebalance = 1,
}
