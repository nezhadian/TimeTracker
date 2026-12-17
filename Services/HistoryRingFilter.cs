using TimeTracker.Models;

namespace TimeTracker.Services;

public static class HistoryRingFilter
{
    public static List<Project> AboveAccuracy(
        IReadOnlyList<WorkSlice> slices,
        IReadOnlyList<Project> known,
        IReadOnlyList<ProjectGoalSnap> snaps,
        long accuracySeconds)
    {
        var seconds = new Dictionary<string, long>();
        var sample = new Dictionary<string, WorkSlice>();
        foreach (var slice in slices)
        {
            if (slice.Open || string.IsNullOrWhiteSpace(slice.ProjectId) || slice.Seconds <= 0)
                continue;
            seconds.TryGetValue(slice.ProjectId, out var total);
            seconds[slice.ProjectId] = total + slice.Seconds;
            sample[slice.ProjectId] = slice;
        }

        var result = new List<Project>();
        var seen = new HashSet<string>();
        foreach (var project in known)
        {
            if (!seconds.TryGetValue(project.Id, out var worked) || worked <= accuracySeconds || !seen.Add(project.Id))
                continue;
            result.Add(Copy(project, snaps));
        }

        foreach (var pair in seconds)
        {
            if (pair.Value <= accuracySeconds || !seen.Add(pair.Key) || !sample.TryGetValue(pair.Key, out var slice))
                continue;
            result.Add(new Project
            {
                Id = pair.Key,
                Name = NameOf(snaps, pair.Key, slice.Name),
                Color = ColorOf(snaps, pair.Key, slice.Color),
                DailyGoalHours = snaps.FirstOrDefault(item => item.ProjectId == pair.Key)?.GoalHours
            });
        }

        return result;
    }

    static Project Copy(Project project, IReadOnlyList<ProjectGoalSnap> snaps)
    {
        var snap = snaps.FirstOrDefault(item => item.ProjectId == project.Id);
        return new Project
        {
            Id = project.Id,
            Name = project.Name,
            Color = project.Color,
            DailyGoalHours = snap?.GoalHours ?? project.DailyGoalHours,
            Enabled = project.Enabled
        };
    }

    static string NameOf(IReadOnlyList<ProjectGoalSnap> snaps, string id, string fallback)
    {
        var snap = snaps.FirstOrDefault(item => item.ProjectId == id);
        if (!string.IsNullOrWhiteSpace(snap?.Name))
            return snap.Name;
        return string.IsNullOrWhiteSpace(fallback) ? "Project" : fallback;
    }

    static string ColorOf(IReadOnlyList<ProjectGoalSnap> snaps, string id, string fallback)
    {
        var snap = snaps.FirstOrDefault(item => item.ProjectId == id);
        if (!string.IsNullOrWhiteSpace(snap?.Color))
            return snap.Color;
        return string.IsNullOrWhiteSpace(fallback) ? "#2EE59D" : fallback;
    }
}
