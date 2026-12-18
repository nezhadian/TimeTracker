namespace TimeTracker.Models;

public sealed class ProjectTask
{
    public string Id { get; set; } = "";
    public string ProjectId { get; set; } = "";
    public string Title { get; set; } = "";
    public bool IsImportant { get; set; }
    public bool IsCompleted { get; set; }
    public int Order { get; set; }
}
