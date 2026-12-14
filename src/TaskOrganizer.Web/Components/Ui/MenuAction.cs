namespace TaskOrganizer.Web.Components.Ui;

/// <summary>Opción de un <c>ActionMenu</c>.</summary>
public sealed record MenuAction(string Label, string IconName, Func<Task> OnSelect, bool Danger = false);
