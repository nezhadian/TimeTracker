using System.IO;
using System.Text.Json;
using TimeTracker.Models;
using TimeTracker.Services;
using TimeTracker.ViewModels;
using Xunit;

namespace TimeTracker.Tests;

public class DashboardPhraseTests
{
    [Fact]
    public void Loading_trims_phrases_and_drops_blanks()
    {
        var folder = TempFolder();
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "settings.json"), """
                {
                  "projects": [
                    {
                      "id": "p1",
                      "name": " Work ",
                      "color": "2ee59d",
                      "sessionLengthMinutes": 40,
                      "enabled": true,
                      "initiationPhrases": ["  Start ", "", "   ", null]
                    },
                    {
                      "id": "p2",
                      "name": "Home",
                      "color": "#3B82F6",
                      "sessionLengthMinutes": 25,
                      "enabled": false
                    }
                  ]
                }
                """);

            var store = new TimeStore();
            store.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);

            Assert.Equal(["Start"], store.Settings.Projects[0].InitiationPhrases);
            Assert.NotNull(store.Settings.Projects[1].InitiationPhrases);
            Assert.Empty(store.Settings.Projects[1].InitiationPhrases);
        }
        finally
        {
            Delete(folder);
        }
    }

    [Fact]
    public void A_missing_phrase_list_loads_as_empty()
    {
        var folder = TempFolder();
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(
                Path.Combine(folder, "settings.json"),
                JsonSerializer.Serialize(new
                {
                    projects = new[]
                    {
                        new { id = "p1", name = "Work", color = "#2EE59D", sessionLengthMinutes = 40, enabled = true }
                    }
                }));

            var store = new TimeStore();
            store.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);

            Assert.Empty(store.Settings.Projects[0].InitiationPhrases);
            Assert.Equal(0, store.Settings.Projects[0].Priority);
            Assert.Equal(ProjectActiveDays.EveryDay, store.Settings.Projects[0].ActiveDays);
            Assert.Equal(0, store.Settings.Projects[0].StartHour);
            Assert.Empty(store.Settings.Projects[0].CustomWeekdays);
        }
        finally
        {
            Delete(folder);
        }
    }

    [Fact]
    public void Saving_projects_keeps_trimmed_phrases_and_drops_empty_rows()
    {
        var folder = TempFolder();
        try
        {
            var store = new TimeStore();
            store.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            store.Settings.Projects[0].InitiationPhrases = ["one", "two"];
            store.SaveSettings(store.Settings);

            var editor = new SettingsViewModel(store, firstRun: false, activeProjectId: null);
            editor.Projects[0].Phrases.Add(new PhraseEdit { Text = "  three " });
            editor.Projects[0].Phrases.Add(new PhraseEdit { Text = "   " });

            Assert.True(editor.TrySaveProjects());
            Assert.Equal(["one", "two", "three"], store.Settings.Projects[0].InitiationPhrases);
            Assert.Equal(["one", "two", "three"], editor.Projects[0].Phrases.Select(phrase => phrase.Text).ToArray());

            var reloaded = new TimeStore();
            reloaded.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            Assert.Equal(["one", "two", "three"], reloaded.Settings.Projects[0].InitiationPhrases);
        }
        finally
        {
            Delete(folder);
        }
    }

    [Fact]
    public void Saving_general_settings_keeps_phrases()
    {
        var folder = TempFolder();
        try
        {
            var store = new TimeStore();
            store.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            store.Settings.Projects[0].InitiationPhrases = ["Keep going"];
            store.SaveSettings(store.Settings);

            var settings = new SettingsViewModel(store, firstRun: false, activeProjectId: null);
            settings.Projects[0].Phrases.Clear();
            settings.DailyGoalText = "8";

            Assert.True(settings.TrySave());
            Assert.Equal(8, store.Settings.DailyGoalHours);
            Assert.Equal(["Keep going"], store.Settings.Projects[0].InitiationPhrases);
        }
        finally
        {
            Delete(folder);
        }
    }

    [Fact]
    public void Pick_skips_disabled_projects_and_uses_the_fallback_phrase()
    {
        var cards = DashboardPhrasePicker.Pick(
            [
                Project("off", "Off", enabled: false, "Hidden"),
                Project("empty", "Empty", enabled: true),
                Project("blank", "Blank", enabled: true, "  "),
                Project("on", "On", enabled: true, "Visible")
            ],
            new Random(1));

        Assert.Equal(["empty", "blank", "on"], cards.Select(card => card.ProjectId).ToArray());
        Assert.Equal(DashboardPhrasePicker.FallbackPhrase, cards[0].Phrase);
        Assert.Equal(DashboardPhrasePicker.FallbackPhrase, cards[1].Phrase);
        Assert.Equal("Visible", cards[2].Phrase);
    }

    [Fact]
    public void Pick_keeps_every_enabled_project_with_a_phrase_in_order()
    {
        var projects = new[]
        {
            Project("a", "A", enabled: true, "A1", "A2"),
            Project("b", "B", enabled: true, "B1"),
            Project("c", "C", enabled: true, "C1", "C2", "C3"),
            Project("off", "Off", enabled: false, "Hidden"),
            Project("d", "D", enabled: true, "D1"),
            Project("e", "E", enabled: true, "E1")
        };

        var first = DashboardPhrasePicker.Pick(projects, new Random(7));
        var second = DashboardPhrasePicker.Pick(projects, new Random(7));

        Assert.Equal(["a", "b", "c", "d", "e"], first.Select(card => card.ProjectId).ToArray());
        Assert.Equal(
            [DashboardCardLook.Card, DashboardCardLook.Card, DashboardCardLook.Card, DashboardCardLook.Muted, DashboardCardLook.Muted],
            first.Select(card => card.Look).ToArray());
        Assert.Equal(first, second);
        foreach (var card in first)
        {
            var project = projects.Single(item => item.Id == card.ProjectId);
            Assert.Contains(card.Phrase, project.InitiationPhrases);
        }
    }

    [Fact]
    public void Pick_chooses_the_phrase_the_random_sequence_points_at()
    {
        var project = Project("a", "A", enabled: true, "First", "Second");

        var first = Assert.Single(DashboardPhrasePicker.Pick([project], new SequenceRandom(0)));
        var second = Assert.Single(DashboardPhrasePicker.Pick([project], new SequenceRandom(1)));

        Assert.Equal("First", first.Phrase);
        Assert.Equal("Second", second.Phrase);
    }

    [Fact]
    public void Pick_uses_the_fallback_when_a_project_has_no_phrase()
    {
        var cards = DashboardPhrasePicker.Pick(
            [Project("a", "A", enabled: true), Project("b", "B", enabled: false, "Nope")],
            new Random(1));

        var card = Assert.Single(cards);
        Assert.Equal("a", card.ProjectId);
        Assert.Equal(DashboardPhrasePicker.FallbackPhrase, card.Phrase);
    }

    [Fact]
    public void Pick_hides_finished_and_off_schedule_projects_and_ranks_the_rest()
    {
        var wednesday = new DateOnly(2026, 12, 16);
        var projects = new[]
        {
            Project("low", "Low", enabled: true, "L"),
            Project("done", "Done", enabled: true, "D"),
            Project("high", "High", enabled: true, "H"),
            Project("odd", "Odd", enabled: true, "O"),
            Project("even", "Even", enabled: true, "E"),
            Project("skip", "Skip", enabled: true, "S"),
            Project("custom", "Custom", enabled: true, "C"),
            Project("other", "Other", enabled: true, "X")
        };
        projects[0].Priority = 1;
        projects[0].DailyGoalHours = 1;
        projects[1].Priority = 9;
        projects[1].DailyGoalHours = 1;
        projects[2].Priority = 5;
        projects[3].Priority = 8;
        projects[3].ActiveDays = ProjectActiveDays.OddDays;
        projects[4].Priority = 3;
        projects[4].ActiveDays = ProjectActiveDays.EvenDays;
        projects[5].Priority = 7;
        projects[5].ActiveDays = ProjectActiveDays.EveryOtherDay;
        projects[6].Priority = 4;
        projects[6].ActiveDays = ProjectActiveDays.Custom;
        projects[6].CustomWeekdays = [(int)DayOfWeek.Wednesday];
        projects[7].Priority = 2;
        projects[7].ActiveDays = ProjectActiveDays.Custom;
        projects[7].CustomWeekdays = [(int)DayOfWeek.Monday];

        var cards = DashboardPhrasePicker.Pick(
            projects,
            new Random(1),
            wednesday,
            new Dictionary<string, long> { ["done"] = 3600, ["low"] = 10 },
            new HashSet<string> { "skip" });

        Assert.Equal(["low", "even", "custom", "high"], cards.Select(card => card.ProjectId).ToArray());
        Assert.Equal(DashboardCardLook.Card, cards[0].Look);
        Assert.True(cards[1].ShowPhrase);
        Assert.True(cards[2].ShowDot);
        Assert.False(cards[3].ShowPhrase);
        Assert.Equal(560, cards[0].Width);
        Assert.Equal(360, cards[^1].Width);
        Assert.True(cards[0].Width > cards[1].Width);
        Assert.True(cards[0].PhraseFontSize > cards[^1].PhraseFontSize);
    }

    [Fact]
    public void Pick_keeps_the_current_phrase_until_a_reshuffle()
    {
        var project = Project("a", "A", enabled: true, "First", "Second");
        var kept = DashboardPhrasePicker.Pick(
            [project],
            new SequenceRandom(0),
            keepPhrases: new Dictionary<string, string> { ["a"] = "Second" });

        Assert.Equal("Second", Assert.Single(kept).Phrase);
    }

    [Fact]
    public void Elapsed_day_ring_keeps_only_work_past_the_time_accuracy()
    {
        var known = new List<Project>
        {
            new() { Id = "long", Name = "Long", Color = "#111111", DailyGoalHours = 2 },
            new() { Id = "short", Name = "Short", Color = "#222222" },
            new() { Id = "none", Name = "None", Color = "#333333" }
        };
        var slices = new List<WorkSlice>
        {
            new() { ProjectId = "long", Name = "Long", Seconds = 200 },
            new() { ProjectId = "short", Name = "Short", Seconds = 180 },
            new() { ProjectId = "gone", Name = "Gone", Color = "#444444", Seconds = 181 }
        };

        var shown = HistoryRingFilter.AboveAccuracy(slices, known, [], accuracySeconds: 180);

        Assert.Equal(["long", "gone"], shown.Select(project => project.Id).ToArray());
        Assert.Equal(2, shown[0].DailyGoalHours);
    }

    [Fact]
    public void Saving_projects_keeps_priority_and_the_chosen_weekdays()
    {
        var folder = TempFolder();
        try
        {
            var store = new TimeStore();
            store.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            var editor = new SettingsViewModel(store, firstRun: false, activeProjectId: null);
            editor.Projects[0].PriorityText = "-3";
            editor.Projects[0].ActiveDays = ProjectActiveDays.Custom;
            editor.Projects[0].Weekdays.Single(day => day.Day == DayOfWeek.Friday).IsChecked = true;

            Assert.True(editor.TrySaveProjects());
            Assert.Equal(-3, store.Settings.Projects[0].Priority);
            Assert.Equal(ProjectActiveDays.Custom, store.Settings.Projects[0].ActiveDays);
            Assert.Equal([(int)DayOfWeek.Friday], store.Settings.Projects[0].CustomWeekdays);

            editor.Projects[0].PriorityText = "1.5";
            Assert.False(editor.TrySaveProjects());

            editor.Projects[0].PriorityText = "-3";
            editor.Projects[0].StartHourText = "8";
            Assert.True(editor.TrySaveProjects());
            Assert.Equal(8, store.Settings.Projects[0].StartHour);

            editor.Projects[0].StartHourText = "25";
            Assert.False(editor.TrySaveProjects());
        }
        finally
        {
            Delete(folder);
        }
    }

    [Fact]
    public void Pick_hides_a_project_until_its_start_hour()
    {
        var project = Project("a", "A", enabled: true, "Go");
        project.StartHour = 8;
        var date = new DateOnly(2026, 12, 18);

        Assert.Empty(DashboardPhrasePicker.Pick([project], new Random(1), date, hour: 7));
        Assert.Equal("a", Assert.Single(DashboardPhrasePicker.Pick([project], new Random(1), date, hour: 8)).ProjectId);

        project.StartHour = 24;
        Assert.Empty(DashboardPhrasePicker.Pick([project], new Random(1), date, hour: 23));
    }

    [Fact]
    public void Drag_order_renumbers_priorities_from_the_top()
    {
        var folder = TempFolder();
        try
        {
            var store = new TimeStore();
            store.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            store.Settings.Projects.Add(new Project
            {
                Id = "b",
                Name = "Second",
                Color = "#3B82F6",
                SessionLengthMinutes = 25,
                Enabled = true,
                Priority = 40
            });
            store.SaveSettings(store.Settings);

            var editor = new SettingsViewModel(store, firstRun: false, activeProjectId: null);
            editor.Projects[0].PriorityText = "9";
            editor.Projects[1].PriorityText = "-4";
            var moved = editor.Projects[0];
            editor.Projects.RemoveAt(0);
            editor.Projects.Add(moved);
            editor.RenumberPrioritiesFromOrder();

            Assert.Equal(["1", "2"], editor.Projects.Select(project => project.PriorityText).ToArray());
            Assert.Equal("Second", editor.Projects[0].Name);
        }
        finally
        {
            Delete(folder);
        }
    }

    static Project Project(string id, string name, bool enabled, params string[] phrases) => new()
    {
        Id = id,
        Name = name,
        Color = "#2EE59D",
        SessionLengthMinutes = 40,
        Enabled = enabled,
        InitiationPhrases = [.. phrases]
    };

    static string TempFolder() => Path.Combine(
        Path.GetTempPath(),
        "timetracker-tests",
        Guid.NewGuid().ToString("N"));

    static void Delete(string folder)
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    sealed class SequenceRandom : Random
    {
        readonly int[] _values;
        int _index;

        public SequenceRandom(params int[] values) => _values = values;

        public override int Next(int maxValue)
        {
            var value = _values[_index++];
            return value % maxValue;
        }
    }
}
