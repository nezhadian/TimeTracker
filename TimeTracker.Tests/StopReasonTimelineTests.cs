using TimeTracker.Models;
using TimeTracker.Services;
using Xunit;

namespace TimeTracker.Tests;

public class StopReasonTimelineTests
{
    [Fact]
    public void One_reason_covers_the_whole_stop()
    {
        var start = At(17, 0);
        var done = Assert.Single(Build(start, start.AddMinutes(30), Row("phone")));
        Assert.Equal("phone", done.Text);
        Assert.Equal(30 * 60, done.Seconds);
    }

    [Fact]
    public void Minutes_on_later_reasons_leave_the_rest_on_the_first()
    {
        var start = At(17, 0);
        var parts = Build(start, start.AddMinutes(30), Row("phone"), Row("water", "5"), Row("lunch", "10"));
        Assert.Equal(["phone", "water", "lunch"], parts.Select(part => part.Text).ToArray());
        Assert.Equal([15 * 60, 5 * 60, 10 * 60], parts.Select(part => part.Seconds).ToArray());
    }

    [Fact]
    public void A_clock_time_starts_that_reason_and_the_previous_one_ends_there()
    {
        var start = At(17, 0);
        var parts = Build(start, start.AddMinutes(30), Row("phone"), Row("lunch", "17:18"));
        Assert.Equal(18 * 60, parts[0].Seconds);
        Assert.Equal(12 * 60, parts[1].Seconds);
    }

    [Fact]
    public void Minutes_before_a_clock_time_sit_just_ahead_of_that_start()
    {
        var start = At(17, 0);
        var parts = Build(start, start.AddMinutes(30), Row("phone"), Row("water", "5"), Row("lunch", "17:18"));
        Assert.Equal([13 * 60, 5 * 60, 12 * 60], parts.Select(part => part.Seconds).ToArray());
    }

    [Fact]
    public void Minutes_after_a_clock_time_keep_their_length_and_the_gap_stays_with_that_reason()
    {
        var start = At(17, 0);
        var parts = Build(start, start.AddMinutes(30), Row("phone"), Row("lunch", "17:18"), Row("email", "5"));
        Assert.Equal([18 * 60, 7 * 60, 5 * 60], parts.Select(part => part.Seconds).ToArray());
    }

    [Fact]
    public void A_clock_time_after_midnight_uses_the_next_day()
    {
        var start = At(23, 50);
        var parts = Build(start, start.AddMinutes(20), Row("phone"), Row("water", "00:05"));
        Assert.Equal(15 * 60, parts[0].Seconds);
        Assert.Equal(5 * 60, parts[1].Seconds);
    }

    [Fact]
    public void A_single_time_past_the_stop_is_rejected()
    {
        var start = At(17, 0);
        var error = Error(start, start.AddMinutes(30), Row("phone"), Row("lunch", "40"));
        Assert.Equal(StopReasonTimeline.TimeOutside, error);
    }

    [Fact]
    public void A_clock_time_outside_the_stop_is_rejected()
    {
        var start = At(17, 0);
        var error = Error(start, start.AddMinutes(30), Row("phone"), Row("lunch", "18:00"));
        Assert.Equal(StopReasonTimeline.TimeOutside, error);
    }

    [Fact]
    public void Durations_that_together_overrun_the_stop_are_rejected()
    {
        var start = At(17, 0);
        var error = Error(start, start.AddMinutes(30), Row("phone"), Row("water", "20"), Row("lunch", "20"));
        Assert.Equal(StopReasonTimeline.TimeTooLong, error);
    }

    [Fact]
    public void An_added_reason_needs_a_time()
    {
        var start = At(17, 0);
        var error = Error(start, start.AddMinutes(30), Row("phone"), Row("lunch", ""));
        Assert.Equal(StopReasonTimeline.TimeRequired, error);
    }

    static IReadOnlyList<StopReasonPart> Build(DateTimeOffset start, DateTimeOffset end, params StopReasonDraft[] rows)
    {
        var ok = StopReasonTimeline.TryBuild(start, end, rows, out var parts, out var error);
        Assert.True(ok, error);
        return parts;
    }

    static string Error(DateTimeOffset start, DateTimeOffset end, params StopReasonDraft[] rows)
    {
        var ok = StopReasonTimeline.TryBuild(start, end, rows, out _, out var error);
        Assert.False(ok);
        return error;
    }

    static StopReasonDraft Row(string text, string? time = null)
        => new() { Text = text, TimeText = time };

    static DateTimeOffset At(int hour, int minute)
    {
        var local = DateTime.Today.AddHours(hour).AddMinutes(minute);
        return new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
    }
}
