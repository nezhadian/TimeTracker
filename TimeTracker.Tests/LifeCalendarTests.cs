using System.IO;
using System.Text.Json;
using TimeTracker.Models;
using TimeTracker.Services;
using TimeTracker.ViewModels;
using Xunit;

namespace TimeTracker.Tests;

public class LifeCalendarTests
{
    static readonly DateOnly Birth = new(1990, 1, 1);

    [Fact]
    public void Calendar_has_one_hundred_twenty_rows_of_forty_eight_dots()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, Birth.AddDays(100));

        Assert.Equal(120, calendar.Years.Count);
        Assert.Equal(120, calendar.ExpectedYears);
        Assert.All(calendar.Years, year => Assert.Equal(48, year.Dots.Count));
        Assert.Equal(5760, calendar.Years.Sum(year => year.Dots.Count));
        Assert.Equal(5760, calendar.TotalDots);

        var first = calendar.Years[0].Dots[0];
        Assert.Equal(0, first.Index);
        Assert.Equal(0, first.Age);
        Assert.Equal(0, first.DotOfYear);
        Assert.Equal(Birth, first.Start);

        var secondYear = calendar.Years[1].Dots[0];
        Assert.Equal(48, secondYear.Index);
        Assert.Equal(1, secondYear.Age);
        Assert.Equal(0, secondYear.DotOfYear);
        Assert.Equal(Birth.AddYears(1), secondYear.Start);

        var last = calendar.Years[119].Dots[47];
        Assert.Equal(5759, last.Index);
        Assert.Equal(119, last.Age);
        Assert.Equal(47, last.DotOfYear);
        Assert.True(last.Start > calendar.Years[119].Dots[46].Start);
        Assert.True(last.Start < Birth.AddYears(120));
    }

    [Fact]
    public void Expected_years_changes_how_many_rows_are_drawn()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, Birth, 90);

        Assert.Equal(90, calendar.ExpectedYears);
        Assert.Equal(90, calendar.Years.Count);
        Assert.Equal(90 * 48, calendar.TotalDots);
    }

    [Fact]
    public void Dots_before_today_are_lived_the_current_dot_is_marked_and_the_rest_is_ahead()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, Birth.AddDays(100));

        Assert.Equal(14, calendar.DotsLived);
        Assert.Equal(14, calendar.CurrentDotIndex);
        Assert.Equal(LifeDotState.Lived, calendar.Years[0].Dots[13].State);
        Assert.Equal(LifeDotState.Current, calendar.Years[0].Dots[14].State);
        Assert.Equal(LifeDotState.Remaining, calendar.Years[0].Dots[15].State);
    }

    [Fact]
    public void On_the_birth_date_only_the_first_dot_is_current()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, Birth);

        Assert.Equal(0, calendar.DotsLived);
        Assert.Equal(0, calendar.CurrentDotIndex);
        Assert.Equal(LifeDotState.Current, calendar.Years[0].Dots[0].State);
        Assert.All(
            calendar.Years.SelectMany(year => year.Dots).Skip(1),
            dot => Assert.Equal(LifeDotState.Remaining, dot.State));
    }

    [Fact]
    public void The_current_year_adds_one_week_on_each_Friday()
    {
        // 1990-01-01 is a Monday. That week does not count until Friday the 5th.
        var beforeFriday = LifeCalendarBuilder.Build(Birth, new DateOnly(1990, 1, 4));
        Assert.Equal(0, beforeFriday.DotsLived);
        Assert.Equal(LifeDotState.Current, beforeFriday.Years[0].Dots[0].State);

        var friday = LifeCalendarBuilder.Build(Birth, new DateOnly(1990, 1, 5));
        Assert.Equal(1, friday.DotsLived);
        Assert.Equal(LifeDotState.Lived, friday.Years[0].Dots[0].State);
        Assert.Equal(LifeDotState.Current, friday.Years[0].Dots[1].State);

        var nextThursday = LifeCalendarBuilder.Build(Birth, new DateOnly(1990, 1, 11));
        Assert.Equal(1, nextThursday.DotsLived);

        var nextFriday = LifeCalendarBuilder.Build(Birth, new DateOnly(1990, 1, 12));
        Assert.Equal(2, nextFriday.DotsLived);
        Assert.Equal(LifeDotState.Current, nextFriday.Years[0].Dots[2].State);
    }

    [Fact]
    public void A_birthday_on_Friday_counts_that_day_and_a_later_birthday_waits_for_the_next_Friday()
    {
        var fridayBirth = new DateOnly(1990, 1, 5);
        Assert.Equal(1, LifeCalendarBuilder.Build(fridayBirth, fridayBirth).DotsLived);

        var saturdayBirth = new DateOnly(1990, 1, 6);
        Assert.Equal(0, LifeCalendarBuilder.Build(saturdayBirth, saturdayBirth).DotsLived);
        Assert.Equal(0, LifeCalendarBuilder.Build(saturdayBirth, new DateOnly(1990, 1, 11)).DotsLived);
        Assert.Equal(1, LifeCalendarBuilder.Build(saturdayBirth, new DateOnly(1990, 1, 12)).DotsLived);
    }

    [Fact]
    public void Extra_Fridays_stay_on_the_last_square_until_the_next_birthday()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, new DateOnly(1990, 12, 31));

        Assert.Equal(47, calendar.DotsLived);
        Assert.Equal(47, calendar.CurrentDotIndex);
        Assert.Equal(LifeDotState.Current, calendar.Years[0].Dots[47].State);
        Assert.Equal(0, calendar.AgeYears);
    }

    [Fact]
    public void Dot_starts_stay_on_equal_slices_of_the_year()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, Birth.AddDays(8));

        Assert.Equal(Birth.AddDays(8), calendar.Years[0].Dots[1].Start);
    }

    [Fact]
    public void Past_the_expected_span_every_dot_is_lived()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, Birth.AddYears(125));

        Assert.Equal(calendar.TotalDots, calendar.DotsLived);
        Assert.Equal(-1, calendar.CurrentDotIndex);
        Assert.True(calendar.IsComplete);
        Assert.All(
            calendar.Years.SelectMany(year => year.Dots),
            dot => Assert.Equal(LifeDotState.Lived, dot.State));
        Assert.Equal(1d, calendar.PercentLived, 6);
        Assert.Equal(0, calendar.DotsAhead);
    }

    [Fact]
    public void Dots_lived_become_years_and_a_place_in_the_year()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, Birth.AddYears(36).AddDays(92));

        Assert.Equal(36 * 48 + 14, calendar.DotsLived);
        Assert.Equal(36, calendar.YearsLived);
        Assert.Equal(36, calendar.AgeYears);
        Assert.Equal(14, calendar.DotsIntoYear);
        Assert.Equal(LifeDotState.Lived, calendar.Years[35].Dots[47].State);
        Assert.Equal(LifeDotState.Current, calendar.Years[36].Dots[14].State);
    }

    [Fact]
    public void Age_years_follow_the_calendar_birthday()
    {
        var birth = new DateOnly(1990, 5, 4);

        Assert.Equal(35, LifeCalendarBuilder.Build(birth, new DateOnly(2026, 5, 3)).AgeYears);
        Assert.Equal(36, LifeCalendarBuilder.Build(birth, new DateOnly(2026, 5, 4)).AgeYears);
        Assert.Equal(36, LifeCalendarBuilder.Build(birth, new DateOnly(2026, 11, 29)).AgeYears);
    }

    [Fact]
    public void Percent_lived_is_the_share_of_the_expected_span()
    {
        var calendar = LifeCalendarBuilder.Build(Birth, Birth.AddYears(12));

        Assert.Equal(576, calendar.DotsLived);
        Assert.Equal(0.1, calendar.PercentLived, 6);
        Assert.Equal(5184, calendar.DotsAhead);
    }

    [Fact]
    public void A_birth_date_in_the_future_counts_as_dot_zero()
    {
        var calendar = LifeCalendarBuilder.Build(new DateOnly(2030, 1, 1), new DateOnly(2026, 1, 1));

        Assert.Equal(0, calendar.DotsLived);
        Assert.Equal(0, calendar.CurrentDotIndex);
        Assert.Equal(LifeDotState.Current, calendar.Years[0].Dots[0].State);
    }

    [Fact]
    public void An_out_of_range_expectancy_falls_back_to_one_hundred_twenty()
    {
        Assert.Equal(120, LifeCalendarBuilder.Build(Birth, Birth, 0).ExpectedYears);
        Assert.Equal(120, LifeCalendarBuilder.Build(Birth, Birth, 200).ExpectedYears);
    }

    [Fact]
    public void Store_saves_and_reloads_the_date_of_birth_and_expected_years()
    {
        var folder = TempFolder();
        try
        {
            var store = new TimeStore();
            store.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            store.SetDateOfBirth(new DateOnly(1990, 5, 4), 100);

            var reloaded = new TimeStore();
            reloaded.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);

            Assert.Equal(new DateOnly(1990, 5, 4), reloaded.Settings.DateOfBirth);
            Assert.Equal(100, reloaded.Settings.ExpectedLifeYears);
        }
        finally
        {
            Delete(folder);
        }
    }

    [Fact]
    public void A_missing_expected_span_loads_as_one_hundred_twenty()
    {
        var folder = TempFolder();
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(
                Path.Combine(folder, "settings.json"),
                JsonSerializer.Serialize(new { dateOfBirth = "1990-05-04", projects = Array.Empty<object>() }));

            var store = new TimeStore();
            store.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);

            Assert.Equal(120, store.Settings.ExpectedLifeYears);
        }
        finally
        {
            Delete(folder);
        }
    }

    [Fact]
    public void Saving_settings_keeps_the_date_of_birth_and_expected_years()
    {
        var folder = TempFolder();
        try
        {
            var store = new TimeStore();
            store.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            store.SetDateOfBirth(new DateOnly(1990, 5, 4), 90);

            var settings = new SettingsViewModel(store, firstRun: false, activeProjectId: null);
            Assert.True(settings.TrySave());
            Assert.Equal(new DateOnly(1990, 5, 4), store.Settings.DateOfBirth);
            Assert.Equal(90, store.Settings.ExpectedLifeYears);

            var reloaded = new TimeStore();
            reloaded.UseFolder(folder, TrackerSettings.CreateDefault(), rememberPath: false);
            Assert.Equal(new DateOnly(1990, 5, 4), reloaded.Settings.DateOfBirth);
            Assert.Equal(90, reloaded.Settings.ExpectedLifeYears);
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
