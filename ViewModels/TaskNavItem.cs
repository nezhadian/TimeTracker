using TimeTracker.Models;

namespace TimeTracker.ViewModels;

public sealed class TaskNavItem
{
    public static TaskNavItem All { get; } = new() { IsAll = true };

    public bool IsAll { get; init; }

    public Project? Project { get; init; }

    public string Id => Project?.Id ?? "";

    public string Name => IsAll ? "All" : Project?.Name ?? "";

    public string Color => Project?.Color ?? "#9AA0A6";

    public bool ShowSwatch => !IsAll;

    public static TaskNavItem From(Project project) => new() { Project = project };
}
