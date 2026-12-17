using CommunityToolkit.Mvvm.ComponentModel;
using TimeTracker.Models;

namespace TimeTracker.ViewModels;

public partial class TaskEdit : ObservableObject
{
    public string Id { get; set; } = "";

    public string ProjectId { get; set; } = "";

    [ObservableProperty]
    private string _title = "";

    [ObservableProperty]
    private bool _isImportant;

    public int Order { get; set; }

    public static TaskEdit From(ProjectTask task) => new()
    {
        Id = task.Id,
        ProjectId = task.ProjectId,
        Title = task.Title,
        IsImportant = task.IsImportant,
        Order = task.Order
    };
}
