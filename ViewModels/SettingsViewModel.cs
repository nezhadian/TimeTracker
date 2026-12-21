using System.Collections.ObjectModel;
using System.IO;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TimeTracker.Models;
using TimeTracker.Services;

namespace TimeTracker.ViewModels;

public partial class PhraseEdit : ObservableObject
{
    [ObservableProperty]
    public partial string Text { get; set; } = "";
}

public partial class ProjectEdit : ObservableObject
{
    public string Id { get; set; } = Guid.NewGuid().ToString("D");

    [ObservableProperty]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial string Color { get; set; } = "#2EE59D";

    [ObservableProperty]
    public partial string GoalText { get; set; } = "";

    [ObservableProperty]
    public partial string SessionLengthText { get; set; } = "40";

    [ObservableProperty]
    public partial bool Enabled { get; set; } = true;

    [ObservableProperty]
    public partial string PriorityText { get; set; } = "0";

    [ObservableProperty]
    public partial string StartHourText { get; set; } = "0";

    [ObservableProperty]
    public partial ProjectActiveDays ActiveDays { get; set; } = ProjectActiveDays.EveryDay;

    public ObservableCollection<PhraseEdit> Phrases { get; } = [];

    public ObservableCollection<WeekdayChoice> Weekdays { get; } = [];

    public bool ShowCustomDays => ActiveDays == ProjectActiveDays.Custom;

    public string ActiveDaysHint => ActiveDays switch
    {
        ProjectActiveDays.EveryOtherDay => "Hidden the day after any work on this project, whether or not the goal was met.",
        ProjectActiveDays.OddDays => "Shown on odd calendar days, such as the 1st, 3rd, and 5th.",
        ProjectActiveDays.EvenDays => "Shown on even calendar days, such as the 2nd, 4th, and 6th.",
        ProjectActiveDays.Custom => "Shown only on the weekdays you check.",
        _ => "Shown every day."
    };

    public IReadOnlyList<ActiveDayChoice> ActiveDayOptions => ProjectSchedule.Options;

    public double ListOpacity => Enabled ? 1 : 0.45;

    public ProjectEdit()
    {
        foreach (var (day, label) in ProjectSchedule.Week)
            Weekdays.Add(new WeekdayChoice(day, label));
    }

    partial void OnEnabledChanged(bool value) => OnPropertyChanged(nameof(ListOpacity));

    partial void OnActiveDaysChanged(ProjectActiveDays value)
    {
        OnPropertyChanged(nameof(ShowCustomDays));
        OnPropertyChanged(nameof(ActiveDaysHint));
    }

    public static ProjectEdit From(Project project)
    {
        var edit = new ProjectEdit
        {
            Id = project.Id,
            Name = project.Name,
            Color = project.Color,
            Enabled = project.Enabled,
            PriorityText = project.Priority.ToString(CultureInfo.CurrentCulture),
            StartHourText = project.StartHour.ToString(CultureInfo.CurrentCulture),
            ActiveDays = Enum.IsDefined(project.ActiveDays) ? project.ActiveDays : ProjectActiveDays.EveryDay,
            SessionLengthText = (project.SessionLengthMinutes > 0 ? project.SessionLengthMinutes : 40)
                .ToString(CultureInfo.CurrentCulture),
            GoalText = project.DailyGoalHours?.ToString("0.##", CultureInfo.CurrentCulture) ?? ""
        };
        var selected = project.CustomWeekdays ?? [];
        foreach (var day in edit.Weekdays)
            day.IsChecked = selected.Contains((int)day.Day);
        foreach (var phrase in project.InitiationPhrases ?? [])
        {
            var trimmed = phrase?.Trim() ?? "";
            if (trimmed.Length > 0)
                edit.Phrases.Add(new PhraseEdit { Text = trimmed });
        }

        return edit;
    }
}

public partial class SettingsViewModel : ObservableObject
{
    readonly TimeStore _store;

    public SettingsViewModel(TimeStore store, bool firstRun, string? activeProjectId)
    {
        _store = store;
        FirstRun = firstRun;
        ActiveProjectId = activeProjectId;
        var settings = store.Settings;
        TimeAccuracyText = settings.ReasonThresholdMinutes.ToString(CultureInfo.CurrentCulture);
        DailyGoalText = settings.DailyGoalHours.ToString("0.##", CultureInfo.CurrentCulture);
        WeeklyGoalText = settings.WeeklyGoalHours.ToString("0.##", CultureInfo.CurrentCulture);
        DataFolder = store.DataFolder ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "TimeTracker");
        foreach (var project in settings.Projects)
            Projects.Add(ProjectEdit.From(project));
        if (Projects.Count == 0)
            Projects.Add(ProjectEdit.From(TrackerSettings.CreateDefault().Projects[0]));
    }

    public bool FirstRun { get; }
    public string? ActiveProjectId { get; set; }
    public ObservableCollection<ProjectEdit> Projects { get; } = [];

    [ObservableProperty]
    public partial string TimeAccuracyText { get; set; } = "3";

    [ObservableProperty]
    public partial string DailyGoalText { get; set; } = "12";

    [ObservableProperty]
    public partial string WeeklyGoalText { get; set; } = "50";

    [ObservableProperty]
    public partial string DataFolder { get; set; } = "";

    [ObservableProperty]
    public partial string ErrorText { get; set; } = "";

    public bool TrySave()
    {
        ErrorText = "";
        if (!int.TryParse(TimeAccuracyText.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out var threshold)
            || threshold < 0
            || threshold > 24 * 60)
        {
            ErrorText = "Time accuracy needs to be a whole number of minutes, from 0 up.";
            return false;
        }

        if (!TryParseHours(DailyGoalText, out var dailyGoal) || dailyGoal <= 0 || dailyGoal > 24)
        {
            ErrorText = "The daily goal needs to be a number of hours greater than 0 and at most 24.";
            return false;
        }

        if (!TryParseHours(WeeklyGoalText, out var weeklyGoal) || weeklyGoal <= 0 || weeklyGoal > 24 * 7)
        {
            ErrorText = "The weekly goal needs to be a number of hours greater than 0 and at most 168.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(DataFolder))
        {
            ErrorText = "Choose a folder for the history.";
            return false;
        }

        return Save(
            _store.Settings.SessionLengthMinutes,
            threshold,
            dailyGoal,
            weeklyGoal,
            DataFolder.Trim(),
            _store.Settings.Projects);
    }

    public bool TrySaveProjects()
    {
        ErrorText = "";
        if (!TryBuildProjects(out var savedProjects))
            return false;

        var current = _store.Settings;
        if (!Save(
            current.SessionLengthMinutes,
            current.ReasonThresholdMinutes,
            current.DailyGoalHours,
            current.WeeklyGoalHours,
            _store.DataFolder ?? DataFolder,
            savedProjects))
            return false;

        for (var i = 0; i < Projects.Count && i < savedProjects.Count; i++)
            ApplySavedFields(Projects[i], savedProjects[i]);
        return true;
    }

    static void ApplySavedFields(ProjectEdit row, Project project)
    {
        row.Name = project.Name;
        row.Color = project.Color;
        for (var i = row.Phrases.Count - 1; i >= 0; i--)
        {
            var trimmed = row.Phrases[i].Text.Trim();
            if (trimmed.Length == 0)
                row.Phrases.RemoveAt(i);
            else
                row.Phrases[i].Text = trimmed;
        }
    }

    bool TryBuildProjects(out List<Project> savedProjects)
    {
        savedProjects = [];
        if (Projects.Count == 0)
        {
            ErrorText = "Keep at least one project.";
            return false;
        }

        foreach (var row in Projects)
        {
            var name = row.Name.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                ErrorText = "Every project needs a name.";
                return false;
            }

            if (!ColorUtil.TryNormalize(row.Color, out var color))
            {
                ErrorText = $"The color for {name} needs to be a hex value such as #2EE59D.";
                return false;
            }

            if (!int.TryParse(row.SessionLengthText.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out var sessionLength)
                || sessionLength < 1
                || sessionLength > 24 * 60)
            {
                ErrorText = $"Focus minutes for {name} needs to be a whole number from 1 to 1440.";
                return false;
            }

            var priorityText = row.PriorityText.Trim();
            if (!int.TryParse(priorityText, NumberStyles.Integer, CultureInfo.CurrentCulture, out var priority)
                && !int.TryParse(priorityText, NumberStyles.Integer, CultureInfo.InvariantCulture, out priority))
            {
                ErrorText = $"Priority for {name} needs to be a whole number.";
                return false;
            }

            var startHourText = row.StartHourText.Trim();
            var startHourParsed = int.TryParse(startHourText, NumberStyles.Integer, CultureInfo.CurrentCulture, out var startHour)
                || int.TryParse(startHourText, NumberStyles.Integer, CultureInfo.InvariantCulture, out startHour);
            if (!startHourParsed || startHour is < 0 or > 24)
            {
                ErrorText = $"Start hour for {name} needs to be a whole number from 0 to 24.";
                return false;
            }

            double? goal = null;
            if (!string.IsNullOrWhiteSpace(row.GoalText))
            {
                if (!TryParseHours(row.GoalText, out var projectGoal) || projectGoal < 0 || projectGoal > 24)
                {
                    ErrorText = $"The daily goal for {name} needs to be empty, or hours from 0 to 24.";
                    return false;
                }

                goal = projectGoal;
            }

            savedProjects.Add(new Project
            {
                Id = string.IsNullOrWhiteSpace(row.Id) ? Guid.NewGuid().ToString("D") : row.Id,
                Name = name,
                Color = color,
                SessionLengthMinutes = sessionLength,
                DailyGoalHours = goal,
                Enabled = row.Enabled,
                Priority = priority,
                StartHour = startHour,
                ActiveDays = Enum.IsDefined(row.ActiveDays) ? row.ActiveDays : ProjectActiveDays.EveryDay,
                CustomWeekdays = row.Weekdays.Where(day => day.IsChecked).Select(day => (int)day.Day).Distinct().OrderBy(day => day).ToList(),
                InitiationPhrases = row.Phrases
                    .Select(phrase => phrase.Text.Trim())
                    .Where(phrase => phrase.Length > 0)
                    .ToList()
            });
        }

        if (savedProjects.All(project => !project.Enabled))
        {
            ErrorText = "Keep at least one project turned on.";
            return false;
        }

        if (ActiveProjectId is not null && savedProjects.All(project => project.Id != ActiveProjectId))
        {
            ErrorText = "The project a live session is counting can't be removed.";
            return false;
        }

        return true;
    }

    bool Save(int sessionLength, int threshold, double dailyGoal, double weeklyGoal, string folder, List<Project> savedProjects)
    {
        var settings = new TrackerSettings
        {
            SessionLengthMinutes = sessionLength,
            ReasonThresholdMinutes = threshold,
            DailyGoalHours = dailyGoal,
            WeeklyGoalHours = weeklyGoal,
            ShowDailyOverview = _store.Settings.ShowDailyOverview,
            DateOfBirth = _store.Settings.DateOfBirth,
            ExpectedLifeYears = _store.Settings.ExpectedLifeYears,
            BreakReasons = _store.Settings.BreakReasons,
            HiddenBreakReasons = _store.Settings.HiddenBreakReasons,
            Projects = savedProjects
        };

        try
        {
            var switching = !_store.HasDataFolder
                || !string.Equals(_store.DataFolder, folder, StringComparison.OrdinalIgnoreCase);
            var destinationHasHistory = File.Exists(Path.Combine(folder, "settings.json"));
            if (switching)
                _store.UseFolder(folder, settings, rememberPath: _store.RememberDataFolder);
            if (!switching || !destinationHasHistory)
                _store.SaveSettings(settings);

            _store.UpdateTodayGoals(DateOnly.FromDateTime(DateTime.Now));
        }
        catch (Exception ex)
        {
            ErrorText = ex.Message;
            return false;
        }

        return true;
    }

    [RelayCommand]
    void AddProject()
    {
        Projects.Add(new ProjectEdit
        {
            Name = "Project " + (Projects.Count + 1),
            Color = ColorUtil.Palette[Projects.Count % ColorUtil.Palette.Length],
            SessionLengthText = "40"
        });
    }

    [RelayCommand]
    void RemoveProject(ProjectEdit? row)
    {
        if (row is null || Projects.Count <= 1)
        {
            ErrorText = "Keep at least one project.";
            return;
        }

        if (row.Id == ActiveProjectId)
        {
            ErrorText = "The project a live session is counting can't be removed.";
            return;
        }

        ErrorText = "";
        Projects.Remove(row);
    }

    public void RenumberPrioritiesFromOrder()
    {
        for (var i = 0; i < Projects.Count; i++)
            Projects[i].PriorityText = (i + 1).ToString(CultureInfo.CurrentCulture);
    }

    static bool TryParseHours(string text, out double hours)
    {
        var trimmed = text.Trim();
        return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.CurrentCulture, out hours)
            || double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out hours);
    }
}
