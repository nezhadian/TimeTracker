using CommunityToolkit.Mvvm.ComponentModel;
using TimeTracker.Models;

namespace TimeTracker.ViewModels;

public partial class TaskEdit : ObservableObject
{
    public string Id { get; set; } = "";

    public string ProjectId { get; set; } = "";

    public string ProjectName { get; set; } = "";

    public string ProjectColor { get; set; } = "#9AA0A6";

    public bool ShowProject { get; set; }

    [ObservableProperty]
    public partial string Title { get; set; } = "";

    [ObservableProperty]
    public partial bool IsImportant { get; set; }

    [ObservableProperty]
    public partial bool IsCompleted { get; set; }

    public int Order { get; set; }

    public bool ShowTitleEditor => !IsCompleted;

    public double RowOpacity => IsCompleted ? 0.5 : 1;

    public static TaskEdit From(ProjectTask task, string projectName, string projectColor, bool showProject) => new()
    {
        Id = task.Id,
        ProjectId = task.ProjectId,
        ProjectName = projectName,
        ProjectColor = projectColor,
        ShowProject = showProject,
        Title = task.Title,
        IsImportant = task.IsImportant,
        IsCompleted = task.IsCompleted,
        Order = task.Order
    };

    partial void OnIsCompletedChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowTitleEditor));
        OnPropertyChanged(nameof(RowOpacity));
    }
}
