using CommunityToolkit.Mvvm.ComponentModel;
using TimeTracker.Models;

namespace TimeTracker.ViewModels;

public partial class TaskEdit : ObservableObject
{
    public string Id { get; set; } = "";

    public string ProjectId { get; set; } = "";

    [ObservableProperty]
    public partial string Title { get; set; } = "";

    [ObservableProperty]
    public partial bool IsImportant { get; set; }

    [ObservableProperty]
    public partial bool IsCompleted { get; set; }

    public int Order { get; set; }

    public static TaskEdit From(ProjectTask task) => new()
    {
        Id = task.Id,
        ProjectId = task.ProjectId,
        Title = task.Title,
        IsImportant = task.IsImportant,
        IsCompleted = task.IsCompleted,
        Order = task.Order
    };
}
