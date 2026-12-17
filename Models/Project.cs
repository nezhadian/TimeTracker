namespace TimeTracker.Models;

public enum ProjectActiveDays
{
    EveryDay,
    EveryOtherDay,
    OddDays,
    EvenDays,
    Custom
}

public sealed class Project
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Color { get; set; } = "#2EE59D";
    public int SessionLengthMinutes { get; set; }
    public double? DailyGoalHours { get; set; }
    public bool Enabled { get; set; } = true;
    public int Priority { get; set; }
    public int StartHour { get; set; }
    public ProjectActiveDays ActiveDays { get; set; } = ProjectActiveDays.EveryDay;
    public List<int> CustomWeekdays { get; set; } = [];
    public List<string> InitiationPhrases { get; set; } = [];
}
