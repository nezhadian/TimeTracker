using System.IO;
using TimeTracker.Models;
using TimeTracker.Services;
using TimeTracker.ViewModels;
using Xunit;

namespace TimeTracker.Tests;

public class LifeCalendarTests
{
    static readonly DateOnly Birth = new(1990, 1, 1);

    [Fact]
    public void Calendar_has_ninety_rows_of_fifty_two_weeks()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, Birth.AddDays(7 * 100));

        Assert.Equal(90, calendar.Years.Count);
        Assert.All(calendar.Years, year => Assert.Equal(52, year.Weeks.Count));
        Assert.Equal(4680, calendar.Years.Sum(year => year.Weeks.Count));
        Assert.Equal(4680, LifeCalendar.TotalWeeks);

        var first = calendar.Years[0].Weeks[0];
        Assert.Equal(0, first.Index);
        Assert.Equal(0, first.Age);
        Assert.Equal(0, first.WeekOfYear);
        Assert.Equal(Birth, first.Start);

        var secondYear = calendar.Years[1].Weeks[0];
        Assert.Equal(52, secondYear.Index);
        Assert.Equal(1, secondYear.Age);
        Assert.Equal(0, secondYear.WeekOfYear);
        Assert.Equal(Birth.AddDays(52 * 7), secondYear.Start);

        var last = calendar.Years[89].Weeks[51];
        Assert.Equal(4679, last.Index);
        Assert.Equal(89, last.Age);
        Assert.Equal(51, last.WeekOfYear);
        Assert.Equal(Birth.AddDays(4679 * 7), last.Start);
    }

    [Fact]
    public void Weeks_before_today_are_lived_the_current_week_is_marked_and_the_rest_is_ahead()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, Birth.AddDays(7 * 100));

        Assert.Equal(100, calendar.WeeksLived);
        Assert.Equal(100, calendar.CurrentWeekIndex);
        Assert.Equal(LifeWeekState.Lived, calendar.Years[1].Weeks[47].State);
        Assert.Equal(LifeWeekState.Current, calendar.Years[1].Weeks[48].State);
        Assert.Equal(LifeWeekState.Remaining, calendar.Years[1].Weeks[49].State);
    }

    [Fact]
    public void On_the_birth_date_only_the_first_week_is_current()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, Birth);

        Assert.Equal(0, calendar.WeeksLived);
        Assert.Equal(0, calendar.CurrentWeekIndex);
        Assert.Equal(LifeWeekState.Current, calendar.Years[0].Weeks[0].State);
        Assert.All(
            calendar.Years.SelectMany(year => year.Weeks).Skip(1),
            week => Assert.Equal(LifeWeekState.Remaining, week.State));
    }

    [Fact]
    public void A_partial_week_stays_on_the_current_week()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, Birth.AddDays(7 * 10 + 6));

        Assert.Equal(10, calendar.WeeksLived);
        Assert.Equal(10, calendar.CurrentWeekIndex);
        Assert.Equal(LifeWeekState.Current, calendar.Years[0].Weeks[10].State);
    }

    [Fact]
    public void Past_ninety_years_every_week_is_lived()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, Birth.AddYears(95));

        Assert.Equal(LifeCalendar.TotalWeeks, calendar.WeeksLived);
        Assert.Equal(-1, calendar.CurrentWeekIndex);
        Assert.True(calendar.IsComplete);
        Assert.All(
            calendar.Years.SelectMany(year => year.Weeks),
            week => Assert.Equal(LifeWeekState.Lived, week.State));
        Assert.Equal(1d, calendar.PercentLived, 6);
        Assert.Equal(0, calendar.WeeksAhead);
    }

    [Fact]
    public void Weeks_lived_become_years_and_weeks()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, Birth.AddDays(7 * (36 * 52 + 12)));

        Assert.Equal(1884, calendar.WeeksLived);
        Assert.Equal(36, calendar.YearsLived);
        Assert.Equal(36, calendar.AgeYears);
        Assert.Equal(12, calendar.WeeksIntoYear);
        Assert.Equal(LifeWeekState.Current, calendar.Years[36].Weeks[12].State);
    }

    [Fact]
    public void Age_years_follow_the_calendar_birthday_not_the_fifty_two_week_rows()
    {
        var birth = new DateOnly(1990, 5, 4);

        Assert.Equal(35, LifeCalendarBuilder.Build(birth, new DateOnly(2026, 5, 3)).AgeYears);
        Assert.Equal(36, LifeCalendarBuilder.Build(birth, new DateOnly(2026, 5, 4)).AgeYears);
        Assert.Equal(36, LifeCalendarBuilder.Build(birth, new DateOnly(2026, 11, 29)).AgeYears);
    }

    [Fact]
    public void Percent_lived_is_the_share_of_the_ninety_year_span()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, Birth.AddDays(7 * 468));

        Assert.Equal(468, calendar.WeeksLived);
        Assert.Equal(0.1, calendar.PercentLived, 6);
        Assert.Equal(4212, calendar.WeeksAhead);
    }

    [Fact]
    public void A_birth_date_in_the_future_counts_as_week_zero()
    {
        var calendar = LifeCalendarBuilder.Build(new DateOnly(2030, 1, 1), new DateOnly(2026, 1, 1));

        Assert.Equal(0, calendar.WeeksLived);
        Assert.Equal(0, calendar.CurrentWeekIndex);
        Assert.Equal(LifeWeekState.Current, calendar.Years[0].Weeks[0].State);
    }

    [Fact]
    public void Store_saves_and_reloads_the_date_of_birth()
    {
        var folder = TempFolder();
        try
        {
            var store = new TimeStore();
            store.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            store.SetDateOfBirth(new DateOnly(1990, 5, 4));

            var reloaded = new TimeStore();
            reloaded.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);

            Assert.Equal(new DateOnly(1990, 5, 4), reloaded.Settings.DateOfBirth);
        }
        finally
        {
            Delete(folder);
        }
    }

    [Fact]
    public void Saving_settings_keeps_the_date_of_birth()
    {
        var folder = TempFolder();
        try
        {
            var store = new TimeStore();
            store.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            store.SetDateOfBirth(new DateOnly(1990, 5, 4));

            var settings = new SettingsViewModel(store, firstRun: false, activeProjectId: null);
            Assert.True(settings.TrySave());
            Assert.Equal(new DateOnly(1990, 5, 4), store.Settings.DateOfBirth);

            var reloaded = new TimeStore();
            reloaded.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            Assert.Equal(new DateOnly(1990, 5, 4), reloaded.Settings.DateOfBirth);
        }
        finally
        {
            Delete(folder);
        }
    }

    [Fact]
    public void A_date_of_birth_in_the_future_is_ignored()
    {
        var folder = TempFolder();
        try
        {
            var settings = TrackerSettings.CreateDefault();
            settings.DateOfBirth = DateOnly.FromDateTime(DateTime.Today).AddDays(1);

            var store = new TimeStore();
            store.UseFolder(folder, settings, rememberPath: false);

            Assert.Null(store.Settings.DateOfBirth);
        }
        finally
        {
            Delete(folder);
        }
    }

    static string TempFolder() => Path.Combine(
        Path.GetTempPath(),
        "timetracker-tests",
        Guid.NewGuid().ToString("N"));

    static void Delete(string folder)
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }
}
