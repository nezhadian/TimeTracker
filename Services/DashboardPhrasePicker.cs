using TimeTracker.Models;

namespace TimeTracker.Services;

public sealed record DashboardPhraseCard(
    string ProjectId,
    string ProjectName,
    string Color,
    string Phrase,
    int Priority,
    double Width,
    double PhraseFontSize);

public static class DashboardPhrasePicker
{
    public const string FallbackPhrase = "JUST DO IT";
    public const int SuggestionCount = 3;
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
        int? hour = null)
    {
        var date = today ?? DateOnly.FromDateTime(DateTime.Today);
        var clockHour = hour ?? DateTime.Now.Hour;
        var ranked = new List<(Project Project, int Index)>();
        var index = 0;
        foreach (var project in projects)
        {
            var order = index++;
            if (!project.Enabled)
                continue;

            var worked = 0L;
            if (workedToday is not null)
                workedToday.TryGetValue(project.Id, out worked);
            var yesterday = workedYesterday?.Contains(project.Id) == true;
            if (!ProjectSchedule.IsScheduled(project, date, yesterday, clockHour))
                continue;
            if (ProjectSchedule.ReachedDailyGoal(project, worked))
                continue;

            ranked.Add((project, order));
        }

        ranked.Sort((left, right) =>
        {
            var byPriority = left.Project.Priority.CompareTo(right.Project.Priority);
            return byPriority != 0 ? byPriority : left.Index.CompareTo(right.Index);
        });

        var shown = ranked.Take(SuggestionCount).ToList();
        var span = shown.Count == 0 ? 0 : shown.Max(item => item.Project.Priority) - shown.Min(item => item.Project.Priority);
        var highest = shown.Count == 0 ? 0 : shown.Max(item => item.Project.Priority);
        var cards = new List<DashboardPhraseCard>(shown.Count);
        foreach (var (project, _) in shown)
        {
            var phrases = PhrasesOf(project);
            var chosen = ChoosePhrase(project.Id, phrases, random, keepPhrases);
            var (width, font) = Size(project.Priority, highest, span);
            cards.Add(new DashboardPhraseCard(project.Id, project.Name, project.Color, chosen, project.Priority, width, font));
        }

        return cards;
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

    static (double Width, double Font) Size(int priority, int highest, int span)
    {
        if (span <= 0)
            return (480, 22);

        var share = (highest - priority) / (double)span;
        return (MinWidth + share * (MaxWidth - MinWidth), MinPhraseFont + share * (MaxPhraseFont - MinPhraseFont));
    }
}
