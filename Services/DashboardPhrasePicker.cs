using TimeTracker.Models;

namespace TimeTracker.Services;

public sealed record DashboardPhraseCard(string ProjectId, string ProjectName, string Color, string Phrase);

public static class DashboardPhrasePicker
{
    public const string FallbackPhrase = "JUST DO IT";

    public static IReadOnlyList<DashboardPhraseCard> Pick(IEnumerable<Project> projects, Random random)
    {
        var cards = new List<DashboardPhraseCard>();
        foreach (var project in projects)
        {
            if (!project.Enabled)
                continue;

            var phrases = new List<string>();
            if (project.InitiationPhrases is not null)
            {
                foreach (var item in project.InitiationPhrases)
                {
                    var trimmed = item?.Trim() ?? "";
                    if (trimmed.Length > 0)
                        phrases.Add(trimmed);
                }
            }

            var chosen = phrases.Count == 0 ? FallbackPhrase : phrases[random.Next(phrases.Count)];
            cards.Add(new DashboardPhraseCard(project.Id, project.Name, project.Color, chosen));
        }

        return cards;
    }
}
