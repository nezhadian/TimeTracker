namespace TimeTracker.Models;

public sealed class StopReasonPart
{
    public string Text { get; init; } = "";
    public Project? Project { get; init; }
    public long Seconds { get; init; }
}

public sealed class StopReasonChoice
{
    public string Text { get; init; } = "";
    public Project? Project { get; init; }
    public IReadOnlyList<StopReasonPart> Parts { get; init; } = [];

    public static StopReasonChoice ForText(string text)
        => new() { Text = text.Trim() };

    public static StopReasonChoice ForProject(Project project)
        => new() { Text = project.Name, Project = project };

    public static StopReasonChoice ForParts(IReadOnlyList<StopReasonPart> parts)
    {
        var first = parts[0];
        return new StopReasonChoice
        {
            Text = first.Text,
            Project = first.Project,
            Parts = parts
        };
    }
}
