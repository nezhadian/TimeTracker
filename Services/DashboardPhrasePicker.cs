using TimeTracker.Models;

namespace TimeTracker.Services;

public sealed record DashboardPhraseCard(string ProjectId, string ProjectName, string Color, string Phrase);

public static class DashboardPhrasePicker
{
    public static IReadOnlyList<DashboardPhraseCard> Pick(IEnumerable<Project> projects, Random random)
    {
        var cards = new List<DashboardPhraseCard>();
        foreach (var project in projects)
        {
            if (!project.Enabled || project.InitiationPhrases is null)
                continue;

            var phrases = new List<string>();
            foreach (var phrase in project.InitiationPhrases)
            {
                var trimmed = phrase?.Trim() ?? "";
                if (trimmed.Length > 0)
                    phrases.Add(trimmed);
            }

            if (phrases.Count == 0)
                continue;

            cards.Add(new DashboardPhraseCard(
                project.Id,
                project.Name,
                project.Color,
                phrases[random.Next(phrases.Count)]));
        }

        return cards;
    }
}
