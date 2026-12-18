using TimeTracker.Models;

namespace TimeTracker.Services;

public enum DashboardCardLook
{
    Card,
    Muted
}

public sealed record DashboardPhraseCard(
    string ProjectId,
    string ProjectName,
    string Color,
    string Phrase,
    int Priority,
    double Width,
    double PhraseFontSize,
    DashboardCardLook Look,
    string FillHex,
    string StrokeHex,
    string ForegroundHex,
    bool ShowPhrase,
    bool ShowDot,
    double BorderWeight,
    double PaddingAmount);

public static class DashboardPhrasePicker
{
    public const string FallbackPhrase = "JUST DO IT";
    public const string MutedHex = "#9AA0A6";
    const double MinWidth = 360;
    const double MaxWidth = 560;
    const double MinPhraseFont = 18;
    const double MaxPhraseFont = 28;

    public static IReadOnlyList<DashboardPhraseCard> Pick(
        IEnumerable<Project> projects,
        Random random,
        DateOnly? today = null,
        IReadOnlyDictionary<string, long>? workedToday = null,
        IReadOnlySet<string>? workedYesterday = null,
        IReadOnlyDictionary<string, string>? keepPhrases = null,
        int? hour = null,
        IReadOnlyDictionary<string, string>? importantTitles = null,
        int accuracySeconds = 0)
    {
        var date = today ?? DateOnly.FromDateTime(DateTime.Today);
        var clockHour = hour ?? DateTime.Now.Hour;
        var ranked = new List<(Project Project, int Index, string? Title)>();
        var index = 0;
        foreach (var project in projects)
        {
            var order = index++;
            if (!project.Enabled)
                continue;

            var worked = 0L;
            if (workedToday is not null)
                workedToday.TryGetValue(project.Id, out worked);
            var title = ImportantTitle(project.Id, importantTitles);
            if (!ProjectSchedule.IsStarted(project, clockHour))
                continue;
            if (title is null)
            {
                var yesterday = workedYesterday?.Contains(project.Id) == true;
                if (!ProjectSchedule.IsScheduled(project, date, yesterday))
                    continue;
            }

            if (ProjectSchedule.ReachedDailyGoal(project, worked, accuracySeconds))
                continue;

            ranked.Add((project, order, title));
        }

        ranked.Sort((left, right) =>
        {
            var byPriority = left.Project.Priority.CompareTo(right.Project.Priority);
            return byPriority != 0 ? byPriority : left.Index.CompareTo(right.Index);
        });

        var span = ranked.Count == 0 ? 0 : ranked.Max(item => item.Project.Priority) - ranked.Min(item => item.Project.Priority);
        var highest = ranked.Count == 0 ? 0 : ranked.Max(item => item.Project.Priority);
        var cards = new List<DashboardPhraseCard>(ranked.Count);
        for (var rank = 0; rank < ranked.Count; rank++)
        {
            var project = ranked[rank].Project;
            var phrases = PhrasesOf(project);
            var chosen = ranked[rank].Title ?? ChoosePhrase(project.Id, phrases, random, keepPhrases);
            var (width, font) = Size(project.Priority, highest, span);
            var painted = Paint(rank);
            cards.Add(new DashboardPhraseCard(
                project.Id,
                project.Name,
                project.Color,
                chosen,
                project.Priority,
                width,
                font,
                painted.Look,
                painted.Fill,
                painted.Stroke,
                painted.Foreground,
                painted.ShowPhrase,
                painted.ShowDot,
                painted.BorderWeight,
                painted.Padding));
        }

        return cards;
    }

    public static Dictionary<string, string> FirstImportantTitles(IEnumerable<ProjectTask> tasks)
    {
        var map = new Dictionary<string, string>();
        foreach (var task in tasks.OrderBy(item => item.Order).ThenBy(item => item.Id, StringComparer.Ordinal))
        {
            if (!task.IsImportant || task.IsCompleted || string.IsNullOrEmpty(task.ProjectId))
                continue;

            var title = task.Title?.Trim() ?? "";
            if (title.Length == 0 || map.ContainsKey(task.ProjectId))
                continue;

            map[task.ProjectId] = title;
        }

        return map;
    }

    static string? ImportantTitle(string projectId, IReadOnlyDictionary<string, string>? importantTitles)
    {
        if (importantTitles is null || !importantTitles.TryGetValue(projectId, out var title))
            return null;

        title = title.Trim();
        return title.Length == 0 ? null : title;
    }

    static List<string> PhrasesOf(Project project)
    {
        var phrases = new List<string>();
        if (project.InitiationPhrases is null)
            return phrases;

        foreach (var item in project.InitiationPhrases)
        {
            var trimmed = item?.Trim() ?? "";
            if (trimmed.Length > 0)
                phrases.Add(trimmed);
        }

        return phrases;
    }

    static string ChoosePhrase(
        string projectId,
        List<string> phrases,
        Random random,
        IReadOnlyDictionary<string, string>? keepPhrases)
    {
        if (keepPhrases is not null
            && keepPhrases.TryGetValue(projectId, out var kept)
            && ((phrases.Count == 0 && kept == FallbackPhrase) || phrases.Contains(kept)))
            return kept;

        return phrases.Count == 0 ? FallbackPhrase : phrases[random.Next(phrases.Count)];
    }

    static (DashboardCardLook Look, string Fill, string Stroke, string Foreground, bool ShowPhrase, bool ShowDot, double BorderWeight, double Padding) Paint(int rank)
    {
        return rank switch
        {
            0 or 1 or 2 => (DashboardCardLook.Card, "ThemeCard", "ThemeStroke", "ThemeText", true, true, 1, 20),
            _ => (DashboardCardLook.Muted, "Transparent", "Transparent", MutedHex, false, false, 0, 4)
        };
    }

    static (double Width, double Font) Size(int priority, int highest, int span)
    {
        if (span <= 0)
            return (480, 22);

        var share = (highest - priority) / (double)span;
        return (MinWidth + share * (MaxWidth - MinWidth), MinPhraseFont + share * (MaxPhraseFont - MinPhraseFont));
    }
}
