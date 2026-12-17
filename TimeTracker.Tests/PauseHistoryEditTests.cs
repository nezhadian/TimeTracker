using TimeTracker.Models;
using TimeTracker.Services;
using Xunit;

namespace TimeTracker.Tests;

public class PauseHistoryEditTests
{
    [Fact]
    public void One_reason_replaces_the_pause()
    {
        var start = At(9, 0);
        var end = start.AddMinutes(20);
        var day = Day(start, end, "old");

        var ok = Apply(day, start, end, Part("phone", 20 * 60));

        Assert.True(ok);
        var stop = Assert.Single(day.Stops);
        Assert.Equal("phone", stop.Reason);
        Assert.Equal(start, stop.Start);
        Assert.Equal(end, stop.End);
        Assert.Equal(20 * 60, stop.Seconds);
        Assert.Empty(day.Slices);
    }

    [Fact]
    public void Several_reasons_split_the_pause()
    {
        var start = At(9, 0);
        var end = start.AddMinutes(30);
        var day = Day(start, end, "");

        var ok = Apply(day, start, end, Part("phone", 15 * 60), Part("water", 5 * 60), Part("lunch", 10 * 60));

        Assert.True(ok);
        Assert.Equal(["phone", "water", "lunch"], day.Stops.Select(stop => stop.Reason).ToArray());
        Assert.Equal([15 * 60, 5 * 60, 10 * 60], day.Stops.Select(stop => stop.Seconds).ToArray());
        Assert.Equal(start, day.Stops[0].Start);
        Assert.Equal(end, day.Stops[^1].End);
    }

    [Fact]
    public void A_project_part_becomes_work_and_the_rest_stays_a_pause()
    {
        var start = At(9, 0);
        var end = start.AddMinutes(30);
        var day = Day(start, end, "");
        var project = new Project { Id = "alpha", Name = "Alpha", Color = "#3B82F6" };

        var ok = Apply(day, start, end,
            Part("phone", 10 * 60),
            new StopReasonPart { Text = project.Name, Project = project, Seconds = 20 * 60 });

        Assert.True(ok);
        var stop = Assert.Single(day.Stops);
        Assert.Equal("phone", stop.Reason);
        Assert.Equal(10 * 60, stop.Seconds);
        var slice = Assert.Single(day.Slices);
        Assert.Equal("alpha", slice.ProjectId);
        Assert.Equal("Alpha", slice.Name);
        Assert.Equal(20 * 60, slice.Seconds);
        Assert.Equal(stop.End, slice.Start);
        Assert.Equal(end, slice.End);
    }

    [Fact]
    public void A_missing_pause_is_left_alone()
    {
        var start = At(9, 0);
        var day = Day(start, start.AddMinutes(10), "kept");

        var ok = Apply(day, start, start.AddMinutes(11), Part("phone", 11 * 60));

        Assert.False(ok);
        Assert.Equal("kept", Assert.Single(day.Stops).Reason);
    }

    [Fact]
    public void A_break_is_not_replaced()
    {
        var start = At(9, 0);
        var end = start.AddMinutes(10);
        var day = Day(start, end, "Long Break");
        day.Stops[0].Kind = "break";

        var ok = Apply(day, start, end, Part("phone", 10 * 60));

        Assert.False(ok);
        Assert.Equal("break", day.Stops[0].Kind);
        Assert.Equal("Long Break", day.Stops[0].Reason);
    }

    [Fact]
    public void A_project_block_can_be_rewritten()
    {
        var start = At(9, 0);
        var end = start.AddMinutes(40);
        var day = new DayFile
        {
            Slices =
            [
                new WorkSlice
                {
                    ProjectId = "alpha",
                    Name = "Alpha",
                    Color = "#3B82F6",
                    Start = start,
                    End = end,
                    Seconds = 40 * 60
                },
                new WorkSlice
                {
                    ProjectId = "beta",
                    Name = "Beta",
                    Color = "#F59E0B",
                    Start = start,
                    End = end,
                    Seconds = 40 * 60
                }
            ]
        };

        var ok = PauseHistoryEdit.TryApply(
            day,
            HistoryEventKind.Work,
            "alpha",
            start,
            end,
            [Part("phone", 40 * 60)]);

        Assert.True(ok);
        Assert.Equal("beta", Assert.Single(day.Slices).ProjectId);
        Assert.Equal("phone", Assert.Single(day.Stops).Reason);
        Assert.Equal(end, day.Stops[0].End);
    }

    [Fact]
    public void A_break_entry_and_its_stop_are_replaced_together()
    {
        var start = At(11, 0);
        var end = start.AddMinutes(15);
        var day = new DayFile
        {
            Stops =
            [
                new StopEntry
                {
                    Kind = "break",
                    Reason = "Short Break",
                    Start = start,
                    End = end,
                    Seconds = 15 * 60
                }
            ],
            Breaks =
            [
                new BreakEntry
                {
                    Reason = "Short Break",
                    Start = start,
                    End = end,
                    PlannedSeconds = 15 * 60
                }
            ]
        };

        var ok = PauseHistoryEdit.TryApply(day, HistoryEventKind.Break, "", start, end, [Part("walk", 15 * 60)]);

        Assert.True(ok);
        Assert.Empty(day.Breaks);
        var stop = Assert.Single(day.Stops);
        Assert.Equal("pause", stop.Kind);
        Assert.Equal("walk", stop.Reason);
        Assert.Equal(start, stop.Start);
        Assert.Equal(end, stop.End);
    }

    static bool Apply(DayFile day, DateTimeOffset start, DateTimeOffset end, params StopReasonPart[] parts)
        => PauseHistoryEdit.TryApply(day, HistoryEventKind.Pause, "", start, end, parts);

    static DayFile Day(DateTimeOffset start, DateTimeOffset end, string reason) => new()
    {
        Date = "2026-12-17",
        Stops =
        [
            new StopEntry
            {
                Kind = "pause",
                Reason = reason,
                Start = start,
                End = end,
                Seconds = (long)(end - start).TotalSeconds
            }
        ]
    };

    static StopReasonPart Part(string text, long seconds) => new() { Text = text, Seconds = seconds };

    static DateTimeOffset At(int hour, int minute)
        => new(2026, 12, 17, hour, minute, 0, TimeSpan.Zero);
}
