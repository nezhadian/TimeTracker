using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using TimeTracker.Models;

namespace TimeTracker.Services;

public sealed class TimeStore
{
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    static readonly object IoLock = new();

    public string? DataFolder { get; private set; }
    public TrackerSettings Settings { get; private set; } = TrackerSettings.CreateDefault();
    public bool RememberDataFolder { get; set; } = true;

    public bool HasDataFolder => !string.IsNullOrWhiteSpace(DataFolder);

    public static string AppSettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TimeTracker",
        "appsettings.json");

    public bool TryLoadExistingFolder()
    {
        var path = ReadDataFolderPath();
        if (string.IsNullOrWhiteSpace(path))
            return false;

        Directory.CreateDirectory(path);
        DataFolder = path;
        Settings = ReadSettings(Path.Combine(path, "settings.json")) ?? TrackerSettings.CreateDefault();
        Normalize(Settings);
        if (!File.Exists(SettingsPath))
            SaveSettings(Settings);
        return true;
    }

    public void UseFolder(string path, TrackerSettings settingsIfNew, bool rememberPath = true)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new InvalidOperationException("Choose a folder for the history.");

        Directory.CreateDirectory(path);
        DataFolder = path;
        if (rememberPath && RememberDataFolder)
            WriteDataFolderPath(path);

        var existing = ReadSettings(SettingsPath);
        if (existing is null)
        {
            Normalize(settingsIfNew);
            Settings = settingsIfNew;
            SaveSettings(Settings);
        }
        else
        {
            Normalize(existing);
            Settings = existing;
        }
    }

    public void SaveSettings(TrackerSettings settings)
    {
        Normalize(settings);
        Settings = settings;
        AtomicWrite(SettingsPath, JsonSerializer.Serialize(settings, Json));
    }

    public void SetDateOfBirth(DateOnly? dateOfBirth, int? expectedLifeYears = null)
    {
        Settings.DateOfBirth = dateOfBirth;
        if (expectedLifeYears is int years)
            Settings.ExpectedLifeYears = years;
        SaveSettings(Settings);
    }

    public LiveState LoadState()
    {
        var state = ReadJson<LiveState>(StatePath) ?? new LiveState();
        state.Session ??= null;
        return state;
    }

    public void SaveState(LiveState state)
        => AtomicWrite(StatePath, JsonSerializer.Serialize(state, Json));

    public bool DayExists(DateOnly date) => File.Exists(DayPath(date));

    public DayFile LoadDay(DateOnly date)
    {
        var file = ReadJson<DayFile>(DayPath(date));
        if (file is null)
        {
            return new DayFile
            {
                Date = date.ToString("yyyy-MM-dd"),
                Totals = GoalsFromSettings()
            };
        }

        file.Date = date.ToString("yyyy-MM-dd");
        file.Slices ??= [];
        file.Stops ??= [];
        file.Breaks ??= [];
        file.Totals ??= GoalsFromSettings();
        file.Totals.PerProject ??= [];
        file.Totals.ProjectGoals ??= [];
        return file;
    }

    public void SaveDay(DayFile day)
    {
        if (!DateOnly.TryParse(day.Date, out var date))
            throw new InvalidOperationException("The day file needs a date.");
        Recompute(day, date);
        AtomicWrite(DayPath(date), JsonSerializer.Serialize(day, Json));
    }

    public IReadOnlyList<ProjectTask> LoadTasks()
    {
        if (!HasDataFolder)
            return [];

        var dir = TasksDirectory;
        if (!Directory.Exists(dir))
            return [];

        var tasks = new List<ProjectTask>();
        foreach (var file in Directory.EnumerateFiles(dir, "*.json").ToList())
        {
            var task = ReadJson<ProjectTask>(file);
            if (task is null)
                continue;

            task.Id = Path.GetFileNameWithoutExtension(file);
            task.ProjectId ??= "";
            task.Title = task.Title?.Trim() ?? "";
            tasks.Add(task);
        }

        return tasks;
    }

    public void SaveTask(ProjectTask task)
    {
        if (string.IsNullOrWhiteSpace(task.Id))
            task.Id = Guid.NewGuid().ToString("D");
        task.ProjectId = task.ProjectId?.Trim() ?? "";
        task.Title = task.Title?.Trim() ?? "";
        AtomicWrite(TaskPath(task.Id), JsonSerializer.Serialize(task, Json));
    }

    public void DeleteTask(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || !HasDataFolder)
            return;

        var path = TaskPath(id);
        lock (IoLock)
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    public bool MoveTask(string taskId, string projectId)
    {
        if (string.IsNullOrWhiteSpace(taskId) || string.IsNullOrWhiteSpace(projectId))
            return false;

        var tasks = LoadTasks();
        var task = tasks.FirstOrDefault(item => item.Id == taskId);
        if (task is null || task.ProjectId == projectId)
            return false;

        var order = 0;
        foreach (var item in tasks)
        {
            if (item.ProjectId == projectId && item.Order >= order)
                order = item.Order + 1;
        }

        task.ProjectId = projectId;
        task.Order = order;
        SaveTask(task);
        return true;
    }

    public JournalEntry LoadJournal(DateOnly date)
    {
        if (!HasDataFolder || !File.Exists(JournalPath(date)))
            return new JournalEntry(date, "", "");

        string text;
        lock (IoLock)
            text = File.ReadAllText(JournalPath(date));
        var (title, body) = JournalText.Parse(text);
        return new JournalEntry(date, title, body);
    }

    public void SaveJournal(DateOnly date, string title, string body)
    {
        if (!JournalText.HasWriting(title, body))
        {
            DeleteJournal(date);
            return;
        }

        AtomicWrite(JournalPath(date), JournalText.Compose(title, body));
    }

    public void DeleteJournal(DateOnly date)
    {
        if (!HasDataFolder)
            return;

        var path = JournalPath(date);
        lock (IoLock)
        {
            if (File.Exists(path))
                File.Delete(path);
        }
    }

    public IReadOnlyList<JournalEntry> ListJournals()
    {
        if (!HasDataFolder)
            return [];

        var dir = JournalDirectory;
        if (!Directory.Exists(dir))
            return [];

        var entries = new List<JournalEntry>();
        foreach (var file in Directory.EnumerateFiles(dir, "*.md").ToList())
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (!DateOnly.TryParseExact(name, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var date))
                continue;

            string text;
            lock (IoLock)
            {
                if (!File.Exists(file))
                    continue;
                text = File.ReadAllText(file);
            }

            var (title, body) = JournalText.Parse(text);
            entries.Add(new JournalEntry(date, title, body));
        }

        entries.Sort((left, right) => right.Date.CompareTo(left.Date));
        return entries;
    }

    public int CountDays()
    {
        var dir = DaysDirectory;
        if (!Directory.Exists(dir))
            return 0;

        var count = 0;
        foreach (var file in Directory.EnumerateFiles(dir, "*.json"))
        {
            if (DateOnly.TryParse(Path.GetFileNameWithoutExtension(file), out _))
                count++;
        }

        return count;
    }

    public Dictionary<DateOnly, HistoryDayLog> ReadHistoryLogs(double fallbackGoalHours)
    {
        var logs = new Dictionary<DateOnly, HistoryDayLog>();
        var dir = DaysDirectory;
        if (!Directory.Exists(dir))
            return logs;

        foreach (var file in Directory.EnumerateFiles(dir, "*.json"))
        {
            if (!DateOnly.TryParse(Path.GetFileNameWithoutExtension(file), out var date))
                continue;

            byte[] bytes;
            lock (IoLock)
            {
                if (!File.Exists(file))
                    continue;
                bytes = File.ReadAllBytes(file);
            }

            if (HistoryCalendarBuilder.TryReadLog(bytes, fallbackGoalHours, out var log))
                logs[date] = log;
        }

        return logs;
    }

    public IEnumerable<DateOnly> ListDays()
    {
        var dir = DaysDirectory;
        if (!Directory.Exists(dir))
            yield break;

        foreach (var file in Directory.EnumerateFiles(dir, "*.json"))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (DateOnly.TryParse(name, out var date))
                yield return date;
        }
    }

    public int ComputeStreak(DateOnly today, long todayWorkSeconds, double todayGoalHours)
    {
        var streak = 0;
        if (GoalMet(todayWorkSeconds, todayGoalHours))
            streak++;

        for (var day = today.AddDays(-1); streak < 5000; day = day.AddDays(-1))
        {
            if (!File.Exists(DayPath(day)))
                break;

            var file = LoadDay(day);
            var work = file.Slices.Where(slice => !slice.Open).Sum(slice => slice.Seconds);
            if (!GoalMet(work, file.Totals.DailyGoalHours))
                break;
            streak++;
        }

        return streak;
    }

    public long ClosedWork(DateOnly date)
    {
        if (!File.Exists(DayPath(date)))
            return 0;
        return LoadDay(date).Slices.Where(slice => !slice.Open).Sum(slice => slice.Seconds);
    }

    public void UpdateTodayGoals(DateOnly today)
    {
        if (!File.Exists(DayPath(today)))
            return;
        var day = LoadDay(today);
        ApplyGoals(day);
        Recompute(day, today);
        AtomicWrite(DayPath(today), JsonSerializer.Serialize(day, Json));
    }

    string SettingsPath => Path.Combine(RequireFolder(), "settings.json");
    string StatePath => Path.Combine(RequireFolder(), "state.json");
    string DaysDirectory => Path.Combine(RequireFolder(), "days");
    string TasksDirectory => Path.Combine(RequireFolder(), "tasks");
    string JournalDirectory => Path.Combine(RequireFolder(), "journal");

    string DayPath(DateOnly date) => Path.Combine(DaysDirectory, date.ToString("yyyy-MM-dd") + ".json");

    string TaskPath(string id) => Path.Combine(TasksDirectory, id + ".json");

    string JournalPath(DateOnly date) => Path.Combine(JournalDirectory, date.ToString("yyyy-MM-dd") + ".md");

    string RequireFolder()
    {
        if (string.IsNullOrWhiteSpace(DataFolder))
            throw new InvalidOperationException("Choose a folder for the history.");
        return DataFolder;
    }

    void Recompute(DayFile day, DateOnly date)
    {
        day.Totals ??= new DayTotals();
        var hadGoals = day.Totals.ProjectGoals.Count > 0 || day.Totals.DailyGoalHours > 0;
        if (!hadGoals || date == TimeMath.LocalDate(DateTimeOffset.Now))
            ApplyGoals(day);

        day.Totals.WorkSeconds = day.Slices.Sum(slice => slice.Seconds);
        day.Totals.StoppedSeconds = day.Stops.Sum(stop => stop.Seconds);
        day.Totals.PerProject = day.Slices
            .GroupBy(slice => slice.ProjectId)
            .Select(group =>
            {
                var last = group.Last();
                return new ProjectTotal
                {
                    ProjectId = group.Key,
                    Name = last.Name,
                    Color = last.Color,
                    Seconds = group.Sum(slice => slice.Seconds)
                };
            })
            .ToList();
    }

    void ApplyGoals(DayFile day)
    {
        day.Totals.DailyGoalHours = Settings.DailyGoalHours;
        day.Totals.ProjectGoals = Settings.Projects.Select(project => new ProjectGoalSnap
        {
            ProjectId = project.Id,
            Name = project.Name,
            Color = project.Color,
            GoalHours = project.DailyGoalHours
        }).ToList();
    }

    DayTotals GoalsFromSettings()
    {
        var totals = new DayTotals();
        var day = new DayFile { Totals = totals };
        ApplyGoals(day);
        return totals;
    }

    static bool GoalMet(long workSeconds, double goalHours)
    {
        var goal = (long)Math.Round(goalHours * 3600d, MidpointRounding.AwayFromZero);
        return goal > 0 && workSeconds >= goal;
    }

    static void Normalize(TrackerSettings settings)
    {
        if (settings.SessionLengthMinutes < 1)
            settings.SessionLengthMinutes = 40;
        if (settings.ReasonThresholdMinutes < 0)
            settings.ReasonThresholdMinutes = 3;
        if (settings.DailyGoalHours <= 0)
            settings.DailyGoalHours = 12;
        if (settings.WeeklyGoalHours <= 0)
            settings.WeeklyGoalHours = 50;
        if (settings.DateOfBirth is { } dateOfBirth && dateOfBirth > DateOnly.FromDateTime(DateTime.Now))
            settings.DateOfBirth = null;
        settings.ExpectedLifeYears = LifeCalendar.ClampExpectedYears(settings.ExpectedLifeYears);
        settings.Projects ??= [];
        foreach (var project in settings.Projects)
        {
            if (string.IsNullOrWhiteSpace(project.Id))
                project.Id = Guid.NewGuid().ToString("D");
            project.Name = project.Name?.Trim() ?? "";
            if (!ColorUtil.TryNormalize(project.Color, out var color))
                color = "#2EE59D";
            project.Color = color;
            if (project.SessionLengthMinutes < 1)
                project.SessionLengthMinutes = settings.SessionLengthMinutes > 0 ? settings.SessionLengthMinutes : 40;
            if (project.DailyGoalHours is < 0)
                project.DailyGoalHours = null;
            if (project.StartHour is < 0 or > 24)
                project.StartHour = 0;
            if (!Enum.IsDefined(project.ActiveDays))
                project.ActiveDays = ProjectActiveDays.EveryDay;
            project.CustomWeekdays = (project.CustomWeekdays ?? [])
                .Where(day => day is >= 0 and <= 6)
                .Distinct()
                .OrderBy(day => day)
                .ToList();
            project.InitiationPhrases = (project.InitiationPhrases ?? [])
                .Select(phrase => phrase?.Trim() ?? "")
                .Where(phrase => phrase.Length > 0)
                .ToList();
        }

        if (settings.Projects.Count == 0 || settings.Projects.All(project => string.IsNullOrWhiteSpace(project.Name)))
            settings.Projects = TrackerSettings.CreateDefault().Projects;

        settings.HiddenBreakReasons ??= [];
        settings.HiddenBreakReasons = DistinctReasons(settings.HiddenBreakReasons, 200);
        settings.HiddenBreakReasons.RemoveAll(IsPresetBreakReason);
        settings.BreakReasons ??= [];
        settings.BreakReasons = DistinctReasons(settings.BreakReasons);
        settings.BreakReasons.RemoveAll(item => IsPresetBreakReason(item) || IsNotLoggedReason(item) || IsHiddenReason(settings, item));
    }

    public const string LongBreakReason = "Long Break";
    public const string ShortBreakReason = "Short Break";
    public const string NotLoggedReason = "NOT LOGGED";

    public static bool IsPresetBreakReason(string? reason)
        => string.Equals(reason?.Trim(), LongBreakReason, StringComparison.OrdinalIgnoreCase)
           || string.Equals(reason?.Trim(), ShortBreakReason, StringComparison.OrdinalIgnoreCase);

    public static bool IsNotLoggedReason(string? reason)
        => string.Equals(reason?.Trim(), NotLoggedReason, StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<string> ListBreakReasons()
        => DistinctReasons(Settings.BreakReasons.Concat(HistoryBreakReasons())
            .Where(reason => !IsPresetBreakReason(reason) && !IsNotLoggedReason(reason) && !IsHiddenReason(Settings, reason)));

    public void RememberBreakReason(string reason)
    {
        reason = reason.Trim();
        if (reason.Length == 0 || IsPresetBreakReason(reason) || IsNotLoggedReason(reason))
            return;

        Settings.BreakReasons ??= [];
        Settings.HiddenBreakReasons ??= [];
        Settings.HiddenBreakReasons.RemoveAll(item => string.Equals(item, reason, StringComparison.OrdinalIgnoreCase));
        Settings.BreakReasons.RemoveAll(item => string.Equals(item, reason, StringComparison.OrdinalIgnoreCase));
        Settings.BreakReasons.Insert(0, reason);
        if (Settings.BreakReasons.Count > 80)
            Settings.BreakReasons.RemoveRange(80, Settings.BreakReasons.Count - 80);
        SaveSettings(Settings);
    }

    public void ForgetBreakReason(string reason)
    {
        reason = reason.Trim();
        if (reason.Length == 0 || IsPresetBreakReason(reason) || IsNotLoggedReason(reason))
            return;

        Settings.BreakReasons ??= [];
        Settings.HiddenBreakReasons ??= [];
        Settings.BreakReasons.RemoveAll(item => string.Equals(item, reason, StringComparison.OrdinalIgnoreCase));
        if (!Settings.HiddenBreakReasons.Exists(item => string.Equals(item, reason, StringComparison.OrdinalIgnoreCase)))
            Settings.HiddenBreakReasons.Add(reason);
        SaveSettings(Settings);
    }

    public void ImportBreakReasonsFromHistory()
    {
        var merged = ListBreakReasons();
        if (merged.Count == 0)
            return;
        if (Settings.BreakReasons.Count == merged.Count
            && Settings.BreakReasons.Zip(merged, (left, right) => string.Equals(left, right, StringComparison.Ordinal)).All(same => same))
            return;
        Settings.BreakReasons = merged.ToList();
        SaveSettings(Settings);
    }

    IEnumerable<string> HistoryBreakReasons()
    {
        foreach (var date in ListDays().OrderByDescending(day => day))
        {
            var day = LoadDay(date);
            foreach (var entry in day.Breaks)
                yield return entry.Reason;
            foreach (var stop in day.Stops)
                yield return stop.Reason;
        }
    }

    static bool IsHiddenReason(TrackerSettings settings, string? reason)
    {
        var text = reason?.Trim() ?? "";
        if (text.Length == 0)
            return false;
        return settings.HiddenBreakReasons.Exists(item => string.Equals(item, text, StringComparison.OrdinalIgnoreCase));
    }

    static List<string> DistinctReasons(IEnumerable<string> reasons, int max = 80)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var reason in reasons)
        {
            var text = reason?.Trim() ?? "";
            if (text.Length == 0 || !seen.Add(text))
                continue;
            result.Add(text);
            if (result.Count >= max)
                break;
        }

        return result;
    }

    T? ReadJson<T>(string path)
    {
        lock (IoLock)
        {
            if (!File.Exists(path))
                return default;
            try
            {
                return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json);
            }
            catch (JsonException)
            {
                var backup = path + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss");
                File.Move(path, backup, overwrite: true);
                return default;
            }
        }
    }

    static TrackerSettings? ReadSettings(string path)
    {
        if (!File.Exists(path))
            return null;
        try
        {
            return JsonSerializer.Deserialize<TrackerSettings>(File.ReadAllText(path), Json);
        }
        catch (JsonException)
        {
            File.Move(path, path + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss"), overwrite: true);
            return null;
        }
    }

    static string? ReadDataFolderPath()
    {
        if (!File.Exists(AppSettingsPath))
            return null;
        try
        {
            var stored = JsonSerializer.Deserialize<AppLocation>(File.ReadAllText(AppSettingsPath), Json);
            return string.IsNullOrWhiteSpace(stored?.DataFolder) ? null : stored.DataFolder;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    static void WriteDataFolderPath(string path)
    {
        AtomicWrite(AppSettingsPath, JsonSerializer.Serialize(new AppLocation { DataFolder = path }, Json));
    }

    static void AtomicWrite(string path, string content)
    {
        lock (IoLock)
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var temp = path + ".tmp";
            File.WriteAllText(temp, content);
            if (File.Exists(path))
                File.Replace(temp, path, null);
            else
                File.Move(temp, path);
        }
    }

    sealed class AppLocation
    {
        public string DataFolder { get; set; } = "";
    }
}
