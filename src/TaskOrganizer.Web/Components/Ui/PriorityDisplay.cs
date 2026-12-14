using TaskOrganizer.Domain.Notes;

namespace TaskOrganizer.Web.Components.Ui;

/// <summary>Nombre visible y clase de color de cada prioridad.</summary>
public static class PriorityDisplay
{
    public static string Label(PriorityLevel priority) => priority switch
    {
        PriorityLevel.Urgent => "Urgente",
        PriorityLevel.Medium => "Medio",
        PriorityLevel.Low => "Bajo",
        _ => "Sin prioridad",
    };

    public static string CssClass(PriorityLevel priority) => priority switch
    {
        PriorityLevel.Urgent => "priority-urgent",
        PriorityLevel.Medium => "priority-medium",
        PriorityLevel.Low => "priority-low",
        _ => "priority-none",
    };
}
