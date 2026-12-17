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
        IReadOnlyDictionary<string, string>? keepPhrases = null)
    {
        var date = today ?? DateOnly.FromDateTime(DateTime.Today);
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
            if (!ProjectSchedule.IsScheduled(project, date, yesterday))
                continue;
            if (ProjectSchedule.ReachedDailyGoal(project, worked))
                continue;

            ranked.Add((project, order));
        }

        ranked.Sort((left, right) =>
        {
            var byPriority = right.Project.Priority.CompareTo(left.Project.Priority);
            return byPriority != 0 ? byPriority : left.Index.CompareTo(right.Index);
        });

        var span = ranked.Count == 0 ? 0 : ranked.Max(item => item.Project.Priority) - ranked.Min(item => item.Project.Priority);
        var cards = new List<DashboardPhraseCard>(ranked.Count);
        foreach (var (project, _) in ranked)
        {
            var phrases = PhrasesOf(project);
            var chosen = ChoosePhrase(project.Id, phrases, random, keepPhrases);
            var (width, font) = Size(project.Priority, ranked.Min(item => item.Project.Priority), span);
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

    static (double Width, double Font) Size(int priority, int lowest, int span)
    {
        if (span <= 0)
            return (480, 22);

        var share = (priority - lowest) / (double)span;
        return (MinWidth + share * (MaxWidth - MinWidth), MinPhraseFont + share * (MaxPhraseFont - MinPhraseFont));
    }
}
