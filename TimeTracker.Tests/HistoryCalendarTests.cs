using System.Globalization;
using System.Text;
using TimeTracker.Models;
using TimeTracker.Services;
using Xunit;

namespace TimeTracker.Tests;

public class HistoryCalendarTests
{
    static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    static readonly DateOnly Today = new(2026, 6, 15);
    static readonly IReadOnlyDictionary<DateOnly, HistoryDayLog> NoLogs = new Dictionary<DateOnly, HistoryDayLog>();

    [Fact]
    public void January_2026_keeps_Saturday_alignment_without_repeating_December()
    {
        var year = Build(2026);

        var firstWeek = year.Weeks[0];
        Assert.True(firstWeek.Days[0].IsOutsideMonth);
        Assert.Null(firstWeek.Days[0].Date);
        Assert.Equal(new DateOnly(2026, 1, 1), firstWeek.Days[5].Date);
        Assert.Equal(DayOfWeek.Thursday, firstWeek.Days[5].Date!.Value.DayOfWeek);
        Assert.Equal(ColorUtil.Palette[0], firstWeek.Days[5].Color);
        Assert.DoesNotContain(Dates(year), date => date == new DateOnly(2025, 12, 27));
    }

    [Fact]
    public void Every_week_runs_Saturday_to_Friday_and_has_seven_days()
    {
        var year = Build(2026);

        Assert.NotEmpty(year.Weeks);
        Assert.All(year.Weeks, week =>
        {
            Assert.Equal(7, week.Days.Count);
            Assert.Equal(DayOfWeek.Saturday, week.Start.DayOfWeek);
            for (var index = 0; index < 7; index++)
            {
                if (week.Days[index].Date is not DateOnly date)
                {
                    Assert.True(week.Days[index].IsOutsideMonth);
                    continue;
                }

                Assert.False(week.Days[index].IsOutsideMonth);
                Assert.Equal(week.Start.AddDays(index), date);
                Assert.Equal((DayOfWeek)(((int)DayOfWeek.Saturday + index) % 7), date.DayOfWeek);
            }
        });
    }

    [Fact]
    public void Each_day_appears_once_and_only_in_its_month()
    {
        var year = Build(2026);
        var dates = Dates(year).ToList();

        Assert.Equal(365, dates.Count);
        Assert.Equal(dates.Count, dates.Distinct().Count());
        Assert.All(dates, date => Assert.Equal(2026, date.Year));
    }

    [Fact]
    public void Month_colors_follow_the_palette_and_weekday_names_start_on_Saturday()
    {
        var year = Build(2026);

        Assert.Equal(ColorUtil.Palette[0], Find(year, new DateOnly(2026, 1, 15)).Color);
        Assert.Equal(ColorUtil.Palette[11], Find(year, new DateOnly(2026, 12, 15)).Color);

        var past = Find(year, new DateOnly(2026, 1, 1));
        Assert.True(past.IsElapsed);
        Assert.False(past.ShowFill);
        Assert.Equal(HistoryCalendarBuilder.Disabled(ColorUtil.Palette[0]), past.BackColor);
        Assert.Equal(HistoryCalendarBuilder.DisabledInk(ColorUtil.Palette[0]), past.Foreground);

        var future = Find(year, new DateOnly(2026, 12, 15));
        Assert.Equal(HistoryCalendarBuilder.Unsaturated(ColorUtil.Palette[11]), future.BackColor);
        Assert.Equal("#000000", future.Foreground);
        Assert.False(future.ShowFill);
        Assert.False(future.IsElapsed);

        var headers = year.WeekdayHeaders;
        var names = Culture.DateTimeFormat.ShortestDayNames;
        Assert.Equal(names[(int)DayOfWeek.Saturday], headers[0]);
        Assert.Equal(names[(int)DayOfWeek.Friday], headers[6]);
        Assert.Equal(7, headers.Count);
    }

    [Fact]
    public void Work_fills_from_the_goal_and_marks_short_or_extra_days()
    {
        var today = new DateOnly(2026, 3, 20);
        var below = new DateOnly(2026, 3, 2);
        var half = new DateOnly(2026, 3, 3);
        var met = new DateOnly(2026, 3, 4);
        var over = new DateOnly(2026, 3, 5);
        var future = new DateOnly(2026, 3, 21);
        var logged = new Dictionary<DateOnly, HistoryDayLog>
        {
            [below] = new(2 * 60, 12),
            [half] = new(6 * 3600, 12),
            [met] = new(12 * 3600, 12),
            [over] = new(13 * 3600, 12),
            [future] = new(4 * 3600, 12)
        };

        var year = HistoryCalendarBuilder.Build(2026, today, null, logged, accuracySeconds: 3 * 60, fallbackGoalHours: 12, [2026], Culture);

        var missed = Find(year, below);
        Assert.True(missed.ShowMarkX);
        Assert.False(missed.ShowFill);
        Assert.Equal(HistoryCalendarBuilder.DisabledInk(ColorUtil.Palette[2]), missed.MarkColor);
        Assert.Equal(HistoryCalendarBuilder.DisabledInk(ColorUtil.Palette[2]), missed.Foreground);
        Assert.Equal(HistoryCalendarBuilder.Disabled(ColorUtil.Palette[2]), missed.BackColor);

        var partial = Find(year, half);
        Assert.True(partial.ShowFill);
        Assert.False(partial.ShowTick);
        Assert.False(partial.ShowMarkX);
        Assert.Equal(0.5, partial.FillRatio, 3);
        Assert.Equal(20d, partial.FillHeight);
        Assert.Equal(ColorUtil.Palette[2], partial.FillColor);
        Assert.Equal(HistoryCalendarBuilder.GlassColor, partial.BackColor);

        var exact = Find(year, met);
        Assert.Equal(1, exact.FillRatio);
        Assert.True(exact.ShowFill);
        Assert.False(exact.ShowTick);

        var extra = Find(year, over);
        Assert.Equal(1, extra.FillRatio);
        Assert.True(extra.ShowFill);
        Assert.True(extra.ShowTick);
        Assert.Equal(ColorUtil.Palette[2], extra.FillColor);

        var ahead = Find(year, future);
        Assert.Equal(HistoryCalendarBuilder.Unsaturated(ColorUtil.Palette[2]), ahead.BackColor);
        Assert.False(ahead.ShowFill);
        Assert.False(ahead.ShowMarkX);
        Assert.False(ahead.ShowTick);
    }

    [Fact]
    public void A_recorded_day_with_no_work_shows_an_x_and_elapsed_empty_days_use_a_faint_month_color()
    {
        var today = new DateOnly(2026, 12, 15);
        var paused = new DateOnly(2026, 12, 10);
        var empty = new DateOnly(2026, 12, 9);
        var logged = new Dictionary<DateOnly, HistoryDayLog>
        {
            [paused] = new(0, 12, HasActivity: true)
        };
        var year = HistoryCalendarBuilder.Build(2026, today, null, logged, 180, 12, [2026], Culture);

        var pause = Find(year, paused);
        Assert.True(pause.ShowMarkX);
        Assert.False(pause.ShowFill);
        Assert.Equal(HistoryCalendarBuilder.Disabled(ColorUtil.Palette[11]), pause.BackColor);
        Assert.Equal(HistoryCalendarBuilder.DisabledInk(ColorUtil.Palette[11]), pause.MarkColor);

        var blank = Find(year, empty);
        Assert.False(blank.ShowMarkX);
        Assert.Equal(HistoryCalendarBuilder.Disabled(ColorUtil.Palette[11]), blank.BackColor);
        Assert.Equal(HistoryCalendarBuilder.DisabledInk(ColorUtil.Palette[11]), blank.Foreground);
        Assert.NotEqual(blank.BackColor, blank.Foreground);
    }

    [Fact]
    public void Day_summary_reads_work_goal_and_activity_without_the_full_file()
    {
        var paused = """
            {"date":"2026-12-10","slices":[],"stops":[{"kind":"pause","seconds":86400,"open":false}],"breaks":[],"totals":{"workSeconds":0,"dailyGoalHours":12,"projectGoals":[{"name":"Default"}]}}
            """;
        Assert.True(HistoryCalendarBuilder.TryReadLog(Encoding.UTF8.GetBytes(paused), 8, out var pause));
        Assert.Equal(0, pause.WorkSeconds);
        Assert.Equal(12, pause.GoalHours);
        Assert.True(pause.HasActivity);

        var worked = """{"slices":[{"seconds":5400,"open":false}],"stops":[],"breaks":[],"totals":{"workSeconds":5400,"dailyGoalHours":10}}""";
        Assert.True(HistoryCalendarBuilder.TryReadLog(Encoding.UTF8.GetBytes(worked), 8, out var work));
        Assert.Equal(5400, work.WorkSeconds);
        Assert.Equal(10, work.GoalHours);
        Assert.True(work.HasActivity);

        var none = """{"slices":[],"stops":[],"breaks":[],"totals":{"workSeconds":0,"dailyGoalHours":0}}""";
        Assert.True(HistoryCalendarBuilder.TryReadLog(Encoding.UTF8.GetBytes(none), 8, out var empty));
        Assert.Equal(0, empty.WorkSeconds);
        Assert.Equal(8, empty.GoalHours);
        Assert.False(empty.HasActivity);
    }

    [Fact]
    public void Logged_today_and_selected_marks_follow_the_date()
    {
        var selected = new DateOnly(2026, 1, 31);
        var logged = new Dictionary<DateOnly, HistoryDayLog>
        {
            [new DateOnly(2026, 1, 15)] = new(3600, 12),
            [selected] = new(8 * 3600, 12)
        };
        var year = HistoryCalendarBuilder.Build(2026, selected, selected, logged, 180, 12, [2026], Culture);

        var week = Assert.Single(year.Weeks, item => item.Start == selected);
        Assert.False(week.IsSelected);
        Assert.Equal("", week.LifeWeekLabel);
        var tile = Assert.Single(week.Days, day => day.Date == selected);
        Assert.True(tile.IsSelected);
        Assert.True(tile.HasLog);
        Assert.True(tile.IsToday);
        Assert.True(tile.ShowFill);
        Assert.False(tile.ShowTick);

        var ordinary = year.Weeks.First(item => item.Start.Month == 6).Days.First(day => day.Date is not null);
        Assert.False(year.Weeks.Single(item => item.Days.Contains(ordinary)).IsSelected);
        Assert.False(ordinary.HasLog);
        Assert.False(ordinary.IsToday);
    }

    [Fact]
    public void Year_stepping_skips_years_with_no_logs_and_stops_at_the_ends()
    {
        var logged = new[] { new DateOnly(2024, 5, 1), new DateOnly(2026, 3, 2) };
        var years = HistoryCalendarBuilder.AvailableYears(logged, currentYear: 2026);

        Assert.Equal([2024, 2026], years);
        Assert.Equal(2026, HistoryCalendarBuilder.Step(years, 2024, 1));
        Assert.Equal(2024, HistoryCalendarBuilder.Step(years, 2024, -1));
        Assert.Equal(2026, HistoryCalendarBuilder.Step(years, 2026, 1));
        Assert.Equal(2024, HistoryCalendarBuilder.Step(years, 2026, -1));

        var first = HistoryCalendarBuilder.Build(2024, Today, null, NoLogs, 180, 12, years, Culture);
        var last = HistoryCalendarBuilder.Build(2026, Today, null, NoLogs, 180, 12, years, Culture);
        Assert.False(first.CanGoPrevious);
        Assert.True(first.CanGoNext);
        Assert.True(last.CanGoPrevious);
        Assert.False(last.CanGoNext);
    }

    [Fact]
    public void The_current_year_stays_reachable_when_it_has_no_logs()
    {
        var years = HistoryCalendarBuilder.AvailableYears([new DateOnly(2024, 1, 2)], currentYear: 2025);

        Assert.Equal([2024, 2025], years);
        Assert.Equal(2025, HistoryCalendarBuilder.Step(years, 2024, 1));
    }

    [Fact]
    public void A_day_outside_the_logged_years_uses_the_nearest_year_and_is_not_repeated()
    {
        var years = HistoryCalendarBuilder.AvailableYears(
            [new DateOnly(2024, 1, 2), new DateOnly(2026, 2, 1)],
            currentYear: 2026);

        Assert.Equal([2024, 2026], years);
        Assert.Equal(2026, HistoryCalendarBuilder.DisplayYear(years, new DateOnly(2025, 12, 27)));

        var year = HistoryCalendarBuilder.Build(2026, Today, null, NoLogs, 180, 12, years, Culture);
        Assert.DoesNotContain(Dates(year), date => date == new DateOnly(2025, 12, 27));
        Assert.Contains(Dates(year), date => date == new DateOnly(2026, 1, 1));
    }

    static HistoryCalendarYear Build(int year)
        => HistoryCalendarBuilder.Build(year, Today, null, NoLogs, 180, 12, [year], Culture);

    [Fact]
    public void Life_week_numbers_count_Saturday_weeks_from_the_birth_week()
    {
        var birth = new DateOnly(1990, 5, 4);
        Assert.Equal(DayOfWeek.Friday, birth.DayOfWeek);
        Assert.Equal(new DateOnly(1990, 4, 28), HistoryCalendarBuilder.WeekStart(birth));
        Assert.Equal(1, HistoryCalendarBuilder.LifeWeekNumber(birth, new DateOnly(1990, 4, 28)));
        Assert.Equal(2, HistoryCalendarBuilder.LifeWeekNumber(birth, new DateOnly(1990, 5, 5)));
        Assert.Null(HistoryCalendarBuilder.LifeWeekNumber(birth, new DateOnly(1990, 4, 21)));
        Assert.Equal("#0001", HistoryCalendarBuilder.LifeWeekLabel(1));
        Assert.Equal("#1878", HistoryCalendarBuilder.LifeWeekLabel(1878));

        var year = HistoryCalendarBuilder.Build(2026, Today, null, NoLogs, 180, 12, [2026], Culture, birth);
        Assert.Equal(year.Weeks[0].LifeWeekNumber + 1, year.Weeks[1].LifeWeekNumber);
        Assert.Equal(HistoryCalendarBuilder.LifeWeekLabel(year.Weeks[0].LifeWeekNumber), year.Weeks[0].LifeWeekLabel);
        Assert.StartsWith("#", year.Weeks[0].LifeWeekLabel);
    }

    [Fact]
    public void Week_summary_totals_projects_and_adds_the_same_pause_across_the_week()
    {
        var saturday = new DateOnly(2026, 12, 12);
        var days = new DayFile[]
        {
            new()
            {
                Date = "2026-12-12",
                Slices =
                [
                    Slice("beta", "Beta", "#F59E0B", 2 * 3600, saturday.ToDateTime(new TimeOnly(11, 0))),
                    Slice("alpha", "Alpha", "#3B82F6", 3 * 3600, saturday.ToDateTime(new TimeOnly(9, 0)))
                ],
                Stops = [new StopEntry { Kind = "pause", Reason = "Lunch", Seconds = 20 * 60, Start = saturday.ToDateTime(new TimeOnly(13, 0)) }]
            },
            new()
            {
                Date = "2026-12-13",
                Slices = [Slice("alpha", "Alpha", "#3B82F6", 3600, saturday.AddDays(1).ToDateTime(new TimeOnly(9, 0)))],
                Stops = [new StopEntry { Kind = "pause", Reason = "Lunch", Seconds = 50 * 60, Start = saturday.AddDays(1).ToDateTime(new TimeOnly(12, 0)) }],
                Breaks = [new BreakEntry { Reason = "Walk", Start = saturday.AddDays(1).ToDateTime(new TimeOnly(15, 0)), End = saturday.AddDays(1).ToDateTime(new TimeOnly(16, 30)) }]
            }
        };

        var summary = HistoryWeekSummaryBuilder.Build(saturday, days, 50, DateTimeOffset.Now, new DateOnly(1990, 5, 4), Culture);

        Assert.Equal(6 * 3600, summary.WorkSeconds);
        Assert.Equal(50 * 3600, summary.GoalSeconds);
        Assert.Contains("Worked 6h of 50h", summary.WorkText);
        Assert.Equal(["Alpha", "Beta"], summary.Projects.Select(project => project.Name).ToArray());

        var now = DateTimeOffset.Now;
        var stops = HistoryTimelineBuilder.BuildStopTotals(days.SelectMany(day => HistoryTimelineBuilder.Build(day, now).Events));
        Assert.Equal(["Walk", "Lunch"], stops.Select(item => item.Label).ToArray());
        Assert.Equal(90 * 60, stops[0].Seconds);
        Assert.Equal(70 * 60, stops[1].Seconds);
        Assert.Equal(2, stops[1].Count);
        Assert.Equal(4 * 3600, summary.Shares[0].Seconds);
        Assert.Equal(2 * 3600, summary.Shares[1].Seconds);
        Assert.StartsWith("#", summary.Title);
    }

    static WorkSlice Slice(string id, string name, string color, long seconds, DateTime start)
        => new()
        {
            ProjectId = id,
            Name = name,
            Color = color,
            Seconds = seconds,
            Start = new DateTimeOffset(start)
        };

    static HistoryCalendarDay Find(HistoryCalendarYear year, DateOnly date)
        => year.Weeks.SelectMany(week => week.Days).Single(day => day.Date == date);

    static IEnumerable<DateOnly> Dates(HistoryCalendarYear year)
        => year.Weeks.SelectMany(week => week.Days).Select(day => day.Date).OfType<DateOnly>();
}
