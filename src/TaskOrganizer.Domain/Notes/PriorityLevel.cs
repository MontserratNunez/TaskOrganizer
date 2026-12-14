namespace TaskOrganizer.Domain.Notes;

/// <summary>Prioridad de una nota. El valor numérico define el orden de los grupos en el TODO.</summary>
public enum PriorityLevel
{
    Urgent = 0,
    Medium = 1,
    Low = 2,
    None = 3,
}
