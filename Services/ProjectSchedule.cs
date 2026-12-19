using TimeTracker.Models;

namespace TimeTracker.Services;

public sealed class ActiveDayChoice
{
    public ProjectActiveDays Kind { get; init; }
    public string Label { get; init; } = "";
}

public sealed partial class WeekdayChoice : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    public WeekdayChoice(DayOfWeek day, string label)
    {
        Day = day;
        Label = label;
    }

    public DayOfWeek Day { get; }
    public string Label { get; }

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty]
    public partial bool IsChecked { get; set; }
}

public static class ProjectSchedule
{
    public static IReadOnlyList<ActiveDayChoice> Options { get; } =
    [
        new() { Kind = ProjectActiveDays.EveryDay, Label = "Every day" },
        new() { Kind = ProjectActiveDays.EveryOtherDay, Label = "Every other day" },
        new() { Kind = ProjectActiveDays.OddDays, Label = "Odd days" },
        new() { Kind = ProjectActiveDays.EvenDays, Label = "Even days" },
        new() { Kind = ProjectActiveDays.Custom, Label = "Custom days" }
    ];

    public static IReadOnlyList<(DayOfWeek Day, string Label)> Week { get; } =
    [
        (DayOfWeek.Monday, "Monday"),
        (DayOfWeek.Tuesday, "Tuesday"),
        (DayOfWeek.Wednesday, "Wednesday"),
        (DayOfWeek.Thursday, "Thursday"),
        (DayOfWeek.Friday, "Friday"),
        (DayOfWeek.Saturday, "Saturday"),
        (DayOfWeek.Sunday, "Sunday")
    ];

    public static bool IsStarted(Project project, int hour) => hour >= project.StartHour;

    public static bool IsScheduled(Project project, DateOnly date, bool workedYesterday)
    {
        return project.ActiveDays switch
        {
            ProjectActiveDays.EveryOtherDay => !workedYesterday,
            ProjectActiveDays.OddDays => date.Day % 2 == 1,
            ProjectActiveDays.EvenDays => date.Day % 2 == 0,
            ProjectActiveDays.Custom => project.CustomWeekdays?.Contains((int)date.DayOfWeek) == true,
            _ => true
        };
    }

    public static bool ReachedDailyGoal(Project project, long workedSeconds, int accuracySeconds = 0)
    {
        if (project.DailyGoalHours is not double hours || hours < 0)
            return false;

        if (hours == 0)
            return workedSeconds > Math.Max(0, accuracySeconds);

        var goal = (long)Math.Round(hours * 3600d, MidpointRounding.AwayFromZero);
        return goal > 0 && workedSeconds >= goal;
    }
}
