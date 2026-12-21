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
    public void A_zero_project_goal_stays_zero()
    {
        var folder = TempFolder();
        try
        {
            var store = new TimeStore();
            store.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            var settings = new SettingsViewModel(store, firstRun: false, activeProjectId: null);
            settings.Projects[0].GoalText = "0";

            Assert.True(settings.TrySaveProjects());
            Assert.Equal(0, store.Settings.Projects[0].DailyGoalHours);

            var reloaded = new TimeStore();
            reloaded.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            Assert.Equal(0, reloaded.Settings.Projects[0].DailyGoalHours);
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

    [Fact]
    public void Task_file_name_is_the_id_and_title_and_star_reload()
    {
        var folder = TempFolder();
        try
        {
            var store = new TimeStore();
            store.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            Assert.Empty(store.LoadTasks());

            var id = Guid.NewGuid().ToString("D");
            store.SaveTask(new ProjectTask
            {
                Id = id,
                ProjectId = "p1",
                Title = "  Write the spec  ",
                IsImportant = true,
                IsCompleted = true,
                Order = 2
            });

            var path = Path.Combine(folder, "tasks", id + ".json");
            Assert.True(File.Exists(path));
            var json = File.ReadAllText(path);
            Assert.Contains("\"isImportant\": true", json, StringComparison.Ordinal);
            Assert.Contains("\"isCompleted\": true", json, StringComparison.Ordinal);

            File.WriteAllText(Path.Combine(folder, "tasks", "broken.json"), "{");

            var reloaded = new TimeStore();
            reloaded.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            var task = Assert.Single(reloaded.LoadTasks());
            Assert.Equal(id, task.Id);
            Assert.Equal("p1", task.ProjectId);
            Assert.Equal("Write the spec", task.Title);
            Assert.True(task.IsImportant);
            Assert.True(task.IsCompleted);
            Assert.Equal(2, task.Order);
        }
        finally
        {
            Delete(folder);
        }
    }

    [Fact]
    public void Move_keeps_the_same_file_and_changes_project()
    {
        var folder = TempFolder();
        try
        {
            var store = new TimeStore();
            store.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            store.SaveTask(new ProjectTask { Id = "task-1", ProjectId = "a", Title = "Write", IsImportant = true, Order = 1 });
            store.SaveTask(new ProjectTask { Id = "task-2", ProjectId = "b", Title = "Other", Order = 4 });

            Assert.False(store.MoveTask("task-1", "a"));
            Assert.True(store.MoveTask("task-1", "b"));

            var path = Path.Combine(folder, "tasks", "task-1.json");
            Assert.True(File.Exists(path));
            Assert.True(File.Exists(Path.Combine(folder, "tasks", "task-2.json")));

            var moved = store.LoadTasks().Single(task => task.Id == "task-1");
            Assert.Equal("b", moved.ProjectId);
            Assert.Equal(5, moved.Order);
            Assert.Equal("Write", moved.Title);
            Assert.True(moved.IsImportant);
        }
        finally
        {
            Delete(folder);
        }
    }

    [Fact]
    public void Pick_uses_the_first_important_title_and_ignores_a_later_one()
    {
        var tasks = new[]
        {
            new ProjectTask { Id = "later", ProjectId = "a", Title = "Later", IsImportant = true, Order = 2 },
            new ProjectTask { Id = "first", ProjectId = "a", Title = "  First  ", IsImportant = true, Order = 1 },
            new ProjectTask { Id = "blank", ProjectId = "a", Title = "   ", IsImportant = true, Order = 0 },
            new ProjectTask { Id = "plain", ProjectId = "a", Title = "Nope", IsImportant = false, Order = -1 }
        };

        var titles = DashboardPhrasePicker.FirstImportantTitles(tasks);
        Assert.Equal("First", Assert.Single(titles).Value);

        var completedFirst = DashboardPhrasePicker.FirstImportantTitles(
        [
            new ProjectTask { Id = "done", ProjectId = "a", Title = "Done", IsImportant = true, IsCompleted = true, Order = 0 },
            tasks[1]
        ]);
        Assert.Equal("First", Assert.Single(completedFirst).Value);

        var project = Project("a", "A", enabled: true, "Phrase");
        var card = Assert.Single(DashboardPhrasePicker.Pick([project], new SequenceRandom(0), importantTitles: titles));
        Assert.Equal("First", card.Phrase);
    }

    [Fact]
    public void Pick_hides_an_off_day_project_when_its_important_task_is_completed()
    {
        var friday = new DateOnly(2026, 12, 18);
        var project = Project("a", "A", enabled: true, "Phrase");
        project.ActiveDays = ProjectActiveDays.Custom;
        project.CustomWeekdays = [(int)DayOfWeek.Monday];
        var tasks = new[]
        {
            new ProjectTask { Id = "done", ProjectId = "a", Title = "Done", IsImportant = true, IsCompleted = true, Order = 1 },
            new ProjectTask { Id = "open", ProjectId = "a", Title = "Still open", IsImportant = true, Order = 2 }
        };

        var open = DashboardPhrasePicker.FirstImportantTitles(tasks);
        Assert.Equal("Still open", Assert.Single(DashboardPhrasePicker.Pick(
            [project], new Random(1), friday, hour: 10, importantTitles: open)).Phrase);

        tasks[1].IsCompleted = true;
        Assert.Empty(DashboardPhrasePicker.Pick(
            [project],
            new Random(1),
            friday,
            hour: 10,
            importantTitles: DashboardPhrasePicker.FirstImportantTitles(tasks)));
    }

    [Fact]
    public void Pick_keeps_a_phrase_for_a_project_with_no_important_task_and_hides_it_off_schedule()
    {
        var friday = new DateOnly(2026, 12, 18);
        var scheduled = Project("on", "On", enabled: true, "Visible");
        var off = Project("off", "Off", enabled: true, "Hidden");
        off.ActiveDays = ProjectActiveDays.Custom;
        off.CustomWeekdays = [(int)DayOfWeek.Monday];

        var cards = DashboardPhrasePicker.Pick([scheduled, off], new Random(1), friday, hour: 10);

        var card = Assert.Single(cards);
        Assert.Equal("on", card.ProjectId);
        Assert.Equal("Visible", card.Phrase);
    }

    [Fact]
    public void Pick_shows_an_unscheduled_important_task_after_the_start_hour_in_priority_order()
    {
        var friday = new DateOnly(2026, 12, 18);
        var early = Project("early", "Early", enabled: true, "Early phrase");
        early.Priority = 1;
        var taskProject = Project("task", "Task", enabled: true, "Hidden phrase");
        taskProject.Priority = 3;
        taskProject.ActiveDays = ProjectActiveDays.Custom;
        taskProject.CustomWeekdays = [(int)DayOfWeek.Monday];
        taskProject.StartHour = 8;
        var late = Project("late", "Late", enabled: true, "Late phrase");
        late.Priority = 5;

        var titles = new Dictionary<string, string> { ["task"] = "Write the spec" };
        var cards = DashboardPhrasePicker.Pick(
            [late, taskProject, early],
            new SequenceRandom(0),
            friday,
            hour: 8,
            keepPhrases: new Dictionary<string, string> { ["early"] = "Early phrase", ["late"] = "Late phrase" },
            importantTitles: titles);

        Assert.Equal(["early", "task", "late"], cards.Select(card => card.ProjectId).ToArray());
        Assert.Equal(["Early phrase", "Write the spec", "Late phrase"], cards.Select(card => card.Phrase).ToArray());
        Assert.Equal(560, cards[0].Width);
        Assert.True(cards[0].Width > cards[1].Width);
        Assert.True(cards[1].Width > cards[2].Width);
        Assert.Equal(360, cards[2].Width);
        Assert.Equal(
            [DashboardCardLook.Card, DashboardCardLook.Card, DashboardCardLook.Card],
            cards.Select(card => card.Look).ToArray());
    }

    [Fact]
    public void Pick_hides_an_important_task_before_the_start_hour()
    {
        var friday = new DateOnly(2026, 12, 18);
        var project = Project("a", "A", enabled: true, "Phrase");
        project.StartHour = 8;
        var titles = new Dictionary<string, string> { ["a"] = "Write" };

        Assert.Empty(DashboardPhrasePicker.Pick([project], new Random(1), friday, hour: 7, importantTitles: titles));
        Assert.Equal("Write", Assert.Single(DashboardPhrasePicker.Pick([project], new Random(1), friday, hour: 8, importantTitles: titles)).Phrase);
    }

    [Fact]
    public void Pick_hides_a_zero_goal_once_work_passes_the_time_accuracy()
    {
        var date = new DateOnly(2026, 12, 18);
        var project = Project("a", "A", enabled: true, "Phrase");
        project.DailyGoalHours = 0;

        var atAccuracy = DashboardPhrasePicker.Pick(
            [project],
            new Random(1),
            date,
            new Dictionary<string, long> { ["a"] = 180 },
            hour: 10,
            accuracySeconds: 180);
        Assert.Equal("Phrase", Assert.Single(atAccuracy).Phrase);

        var pastAccuracy = DashboardPhrasePicker.Pick(
            [project],
            new Random(1),
            date,
            new Dictionary<string, long> { ["a"] = 181 },
            hour: 10,
            accuracySeconds: 180);
        Assert.Empty(pastAccuracy);
    }

    [Fact]
    public void Pick_hides_a_project_after_the_daily_goal_when_every_task_is_completed()
    {
        var project = Project("a", "A", enabled: true, "Phrase");
        project.DailyGoalHours = 1;
        var tasks = new[]
        {
            new ProjectTask { Id = "done", ProjectId = "a", Title = "Write", IsImportant = true, IsCompleted = true, Order = 1 }
        };

        var cards = DashboardPhrasePicker.Pick(
            [project],
            new Random(1),
            new DateOnly(2026, 12, 18),
            new Dictionary<string, long> { ["a"] = 3600 },
            hour: 10,
            importantTitles: DashboardPhrasePicker.FirstImportantTitles(tasks),
            openTaskProjects: DashboardPhrasePicker.ProjectsWithOpenTasks(tasks));

        Assert.Empty(cards);
    }

    [Fact]
    public void Pick_keeps_an_active_day_project_until_its_open_task_is_completed()
    {
        var friday = new DateOnly(2026, 12, 18);
        var project = Project("a", "A", enabled: true, "Phrase");
        project.DailyGoalHours = 1;
        project.Priority = 2;
        var other = Project("b", "B", enabled: true, "Other");
        other.Priority = 1;
        other.DailyGoalHours = 2;
        var tasks = new[]
        {
            new ProjectTask { Id = "open", ProjectId = "a", Title = "Write", Order = 1 }
        };
        var open = DashboardPhrasePicker.ProjectsWithOpenTasks(tasks);
        var titles = DashboardPhrasePicker.FirstOpenTitles(tasks);

        var kept = DashboardPhrasePicker.Pick(
            [other, project],
            new Random(1),
            friday,
            new Dictionary<string, long> { ["a"] = 3600 },
            hour: 10,
            openTaskProjects: open,
            openTaskTitles: titles);
        Assert.Equal(["b", "a"], kept.Select(card => card.ProjectId).ToArray());
        Assert.Equal("Write", kept[1].Phrase);
        Assert.Equal(560, kept[0].Width);
        Assert.Equal(360, kept[1].Width);

        tasks[0].IsCompleted = true;
        Assert.Equal(
            ["b"],
            DashboardPhrasePicker.Pick(
                [other, project],
                new Random(1),
                friday,
                new Dictionary<string, long> { ["a"] = 3600 },
                hour: 10,
                openTaskProjects: DashboardPhrasePicker.ProjectsWithOpenTasks(tasks)).Select(card => card.ProjectId).ToArray());
    }

    [Fact]
    public void Pick_keeps_an_important_task_on_an_active_day_after_the_daily_goal()
    {
        var project = Project("a", "A", enabled: true, "Phrase");
        project.DailyGoalHours = 0;
        var titles = new Dictionary<string, string> { ["a"] = "Write" };

        var cards = DashboardPhrasePicker.Pick(
            [project],
            new Random(1),
            new DateOnly(2026, 12, 18),
            new Dictionary<string, long> { ["a"] = 181 },
            hour: 10,
            importantTitles: titles,
            accuracySeconds: 180);

        Assert.Equal("Write", Assert.Single(cards).Phrase);
    }

    [Fact]
    public void Pick_still_hides_an_open_task_before_the_start_hour()
    {
        var friday = new DateOnly(2026, 12, 18);
        var project = Project("a", "A", enabled: true, "Phrase");
        project.StartHour = 8;
        project.DailyGoalHours = 1;
        var open = new HashSet<string> { "a" };

        Assert.Empty(DashboardPhrasePicker.Pick(
            [project],
            new Random(1),
            friday,
            new Dictionary<string, long> { ["a"] = 3600 },
            hour: 7,
            openTaskProjects: open));
        Assert.Equal("a", Assert.Single(DashboardPhrasePicker.Pick(
            [project],
            new Random(1),
            friday,
            new Dictionary<string, long> { ["a"] = 3600 },
            hour: 8,
            openTaskProjects: open)).ProjectId);
    }

    [Fact]
    public void Pick_does_not_keep_an_off_day_project_for_a_plain_open_task()
    {
        var friday = new DateOnly(2026, 12, 18);
        var project = Project("a", "A", enabled: true, "Phrase");
        project.ActiveDays = ProjectActiveDays.Custom;
        project.CustomWeekdays = [(int)DayOfWeek.Monday];
        project.DailyGoalHours = 1;

        Assert.Empty(DashboardPhrasePicker.Pick(
            [project],
            new Random(1),
            friday,
            new Dictionary<string, long> { ["a"] = 10 },
            hour: 10,
            openTaskProjects: new HashSet<string> { "a" }));
    }

    [Fact]
    public void Pick_hides_an_off_day_important_task_after_the_daily_goal()
    {
        var friday = new DateOnly(2026, 12, 18);
        var project = Project("a", "A", enabled: true, "Phrase");
        project.ActiveDays = ProjectActiveDays.Custom;
        project.CustomWeekdays = [(int)DayOfWeek.Monday];
        project.DailyGoalHours = 1;
        var titles = new Dictionary<string, string> { ["a"] = "Write" };

        Assert.Equal("Write", Assert.Single(DashboardPhrasePicker.Pick(
            [project],
            new Random(1),
            friday,
            new Dictionary<string, long> { ["a"] = 10 },
            hour: 10,
            importantTitles: titles)).Phrase);

        Assert.Empty(DashboardPhrasePicker.Pick(
            [project],
            new Random(1),
            friday,
            new Dictionary<string, long> { ["a"] = 3600 },
            hour: 10,
            importantTitles: titles));
    }

    [Fact]
    public void Pick_uses_the_open_task_title_when_that_task_keeps_the_project_visible()
    {
        var friday = new DateOnly(2026, 12, 18);
        var project = Project("a", "A", enabled: true, "Phrase");
        project.DailyGoalHours = 1;
        var tasks = new[]
        {
            new ProjectTask { Id = "later", ProjectId = "a", Title = "Later", Order = 2 },
            new ProjectTask { Id = "first", ProjectId = "a", Title = "  Write the spec  ", Order = 1 },
            new ProjectTask { Id = "done", ProjectId = "a", Title = "Done", IsCompleted = true, Order = 0 }
        };

        var underGoal = Assert.Single(DashboardPhrasePicker.Pick(
            [project],
            new SequenceRandom(0),
            friday,
            new Dictionary<string, long> { ["a"] = 10 },
            hour: 10,
            openTaskProjects: DashboardPhrasePicker.ProjectsWithOpenTasks(tasks),
            openTaskTitles: DashboardPhrasePicker.FirstOpenTitles(tasks)));
        Assert.Equal("Phrase", underGoal.Phrase);

        var kept = Assert.Single(DashboardPhrasePicker.Pick(
            [project],
            new SequenceRandom(0),
            friday,
            new Dictionary<string, long> { ["a"] = 3600 },
            hour: 10,
            openTaskProjects: DashboardPhrasePicker.ProjectsWithOpenTasks(tasks),
            openTaskTitles: DashboardPhrasePicker.FirstOpenTitles(tasks)));
        Assert.Equal("Write the spec", kept.Phrase);
    }

    [Fact]
    public void Pick_keeps_priority_order_and_card_size_when_titles_are_present()
    {
        var friday = new DateOnly(2026, 12, 18);
        var low = Project("low", "Low", enabled: true, "Low phrase");
        low.Priority = 1;
        var mid = Project("mid", "Mid", enabled: true, "Mid phrase");
        mid.Priority = 3;
        var high = Project("high", "High", enabled: true, "High phrase");
        high.Priority = 8;
        var last = Project("last", "Last", enabled: true, "Last phrase");
        last.Priority = 9;

        var plain = DashboardPhrasePicker.Pick([high, low, mid, last], new Random(1), friday, hour: 10);
        var titled = DashboardPhrasePicker.Pick(
            [high, low, mid, last],
            new Random(1),
            friday,
            hour: 10,
            importantTitles: new Dictionary<string, string>
            {
                ["low"] = "Spec",
                ["mid"] = "Draft",
                ["high"] = "Ship",
                ["last"] = "Later"
            });

        Assert.Equal(plain.Select(card => card.ProjectId), titled.Select(card => card.ProjectId));
        Assert.Equal(plain.Select(card => card.Width), titled.Select(card => card.Width));
        Assert.Equal(plain.Select(card => card.PhraseFontSize), titled.Select(card => card.PhraseFontSize));
        Assert.Equal(plain.Select(card => card.Look), titled.Select(card => card.Look));
        Assert.Equal(plain.Select(card => card.ShowPhrase), titled.Select(card => card.ShowPhrase));
        Assert.Equal(["Spec", "Draft", "Ship", "Later"], titled.Select(card => card.Phrase).ToArray());
        Assert.True(titled[0].ShowPhrase);
        Assert.Equal(DashboardCardLook.Muted, titled[3].Look);
        Assert.False(titled[3].ShowPhrase);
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
