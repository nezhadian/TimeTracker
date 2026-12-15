using System.Globalization;
using TimeTracker.Models;

namespace TimeTracker.Services;

public sealed class HistoryWeekSummary
{
    public string Title { get; init; } = "";
    public string WorkText { get; init; } = "";
    public long WorkSeconds { get; init; }
    public long GoalSeconds { get; init; }
    public IReadOnlyList<HistoryWeekShare> Shares { get; init; } = [];
    public IReadOnlyList<HistoryProjectTotal> Projects { get; init; } = [];
}

public static class HistoryWeekSummaryBuilder
{
    public static HistoryWeekSummary Build(
        DateOnly weekStart,
        IReadOnlyList<DayFile> days,
        double goalHours,
        DateTimeOffset now,
        DateOnly? birthDate,
        CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        if (goalHours <= 0)
            goalHours = 50;

        long work = 0;
        var projects = new Dictionary<string, ProjectWork>(StringComparer.Ordinal);

        foreach (var day in days)
        {
            foreach (var slice in day.Slices)
            {
                var seconds = Worked(slice, now);
                if (seconds <= 0)
                    continue;

                work += seconds;
                var id = string.IsNullOrWhiteSpace(slice.ProjectId) ? slice.Name : slice.ProjectId;
                if (!projects.TryGetValue(id, out var project))
                {
                    project = new ProjectWork(
                        string.IsNullOrWhiteSpace(slice.Name) ? "Project" : slice.Name,
                        string.IsNullOrWhiteSpace(slice.Color) ? "#2EE59D" : slice.Color,
                        slice.Start.UtcTicks);
                    projects[id] = project;
                }
                else if (slice.Start.UtcTicks < project.First)
                {
                    project.First = slice.Start.UtcTicks;
                }

                project.Seconds += seconds;
            }
        }

        var ordered = projects.Values.OrderBy(item => item.First).ThenBy(item => item.Name, StringComparer.CurrentCulture).ToList();
        var shares = new List<HistoryWeekShare>(ordered.Count);
        var totals = new List<HistoryProjectTotal>(ordered.Count);
        foreach (var project in ordered)
        {
            var duration = TimeMath.FormatShort(project.Seconds);
            shares.Add(new HistoryWeekShare
            {
                Name = project.Name,
                Color = project.Color,
                Seconds = project.Seconds,
                ToolTip = project.Name + " · " + duration
            });
            totals.Add(new HistoryProjectTotal
            {
                Name = project.Name,
                Color = project.Color,
                Seconds = project.Seconds,
                DurationText = duration
            });
        }

        var end = weekStart.AddDays(6);
        var range = weekStart.Year == end.Year
            ? weekStart.ToString("ddd d MMM", culture) + " – " + end.ToString("ddd d MMM yyyy", culture)
            : weekStart.ToString("ddd d MMM yyyy", culture) + " – " + end.ToString("ddd d MMM yyyy", culture);
        var life = HistoryCalendarBuilder.LifeWeekLabel(HistoryCalendarBuilder.LifeWeekNumber(birthDate, weekStart));
        var title = string.IsNullOrEmpty(life) ? range : life + "  ·  " + range;

        return new HistoryWeekSummary
        {
            Title = title,
            WorkText = string.Format(culture, "Worked {0} of {1}", TimeMath.FormatShort(work), TimeMath.FormatGoal(goalHours)),
            WorkSeconds = work,
            GoalSeconds = (long)Math.Round(goalHours * 3600d, MidpointRounding.AwayFromZero),
            Shares = shares,
            Projects = totals
        };
    }

    static long Worked(WorkSlice slice, DateTimeOffset now)
    {
        var seconds = slice.Seconds;
        if (slice.Open)
            seconds = Math.Max(seconds, TimeMath.SecondsBetween(slice.Start, slice.End ?? now));
        return seconds > 0 ? seconds : 0;
    }

    sealed class ProjectWork(string name, string color, long first)
    {
        public string Name { get; } = name;
        public string Color { get; } = color;
        public long First { get; set; } = first;
        public long Seconds { get; set; }
    }
}
