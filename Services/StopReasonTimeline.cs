using System.Globalization;
using TimeTracker.Models;

namespace TimeTracker.Services;

public sealed class StopReasonDraft
{
    public string Text { get; init; } = "";
    public Project? Project { get; init; }
    public string? TimeText { get; init; }
}

public static class StopReasonTimeline
{
    public const string ReasonRequired = "A reason is required.";
    public const string TimeRequired = "Enter a time for each added reason.";
    public const string TimeFormat = "Enter minutes, or a time like 17:18.";
    public const string TimeOutside = "That time is outside this stop.";
    public const string TimeTooLong = "Those times are longer than this stop.";

    public static bool TryBuild(
        DateTimeOffset stoppedAt,
        DateTimeOffset continueAt,
        IReadOnlyList<StopReasonDraft> rows,
        out IReadOnlyList<StopReasonPart> parts,
        out string error)
    {
        parts = [];
        error = "";
        if (rows.Count == 0 || rows.Any(row => !HasReason(row)))
            return Fail(ReasonRequired, out parts, out error);

        var window = TimeMath.SecondsBetween(stoppedAt, continueAt);
        if (rows.Count == 1)
        {
            parts = [Part(rows[0], Math.Max(window, 0))];
            return true;
        }

        if (window <= 0)
            return Fail(TimeOutside, out parts, out error);

        var count = rows.Count;
        var durations = new long[count];
        var isMinutes = new bool[count];
        var starts = new long?[count];
        var ends = new long?[count];
        starts[0] = 0;

        long lastClock = 0;
        for (var i = 1; i < count; i++)
        {
            var time = rows[i].TimeText?.Trim() ?? "";
            if (time.Length == 0)
                return Fail(TimeRequired, out parts, out error);

            if (time.Contains(':'))
            {
                if (!TryParseClock(time, out var hour, out var minute))
                    return Fail(TimeFormat, out parts, out error);
                if (!TryResolveClock(stoppedAt, continueAt, hour, minute, out var instant))
                    return Fail(TimeOutside, out parts, out error);

                var offset = TimeMath.SecondsBetween(stoppedAt, instant);
                if (offset <= 0 || offset >= window || offset <= lastClock)
                    return Fail(TimeOutside, out parts, out error);

                starts[i] = offset;
                lastClock = offset;
                continue;
            }

            if (!TryParseMinutes(time, out var minutes))
                return Fail(TimeFormat, out parts, out error);

            var duration = minutes * 60L;
            if (duration > window)
                return Fail(TimeOutside, out parts, out error);

            isMinutes[i] = true;
            durations[i] = duration;
        }

        for (var i = 1; i < count; i++)
        {
            if (!isMinutes[i] || starts[i] is not null)
                continue;

            var end = i;
            long sum = 0;
            while (end < count && isMinutes[end] && starts[end] is null)
            {
                sum += durations[end];
                end++;
            }

            if (starts[i - 1] is not long previousStart)
                return Fail(TimeTooLong, out parts, out error);

            var boundary = end < count ? starts[end] : window;
            if (boundary is not long anchor || anchor - sum <= previousStart)
                return Fail(TimeTooLong, out parts, out error);

            var cursor = anchor - sum;
            ends[i - 1] = cursor;
            for (var index = i; index < end; index++)
            {
                starts[index] = cursor;
                cursor += durations[index];
                ends[index] = cursor;
            }

            i = end - 1;
        }

        for (var i = 0; i < count; i++)
        {
            if (ends[i] is not null)
                continue;
            if (starts[i] is not long start)
                return Fail(TimeTooLong, out parts, out error);

            var boundary = i + 1 < count ? starts[i + 1] : window;
            if (boundary is not long next || next <= start)
                return Fail(i + 1 < count && starts[i + 1] is not null ? TimeOutside : TimeTooLong, out parts, out error);

            ends[i] = next;
        }

        var built = new List<StopReasonPart>(count);
        long covered = 0;
        for (var i = 0; i < count; i++)
        {
            var start = starts[i] ?? -1;
            var finish = ends[i] ?? -1;
            if (start != covered || finish <= start)
                return Fail(TimeTooLong, out parts, out error);

            built.Add(Part(rows[i], finish - start));
            covered = finish;
        }

        if (covered != window)
            return Fail(TimeTooLong, out parts, out error);

        parts = built;
        return true;
    }

    static bool Fail(string message, out IReadOnlyList<StopReasonPart> parts, out string error)
    {
        parts = [];
        error = message;
        return false;
    }

    static bool HasReason(StopReasonDraft row)
        => row.Project is not null || !string.IsNullOrWhiteSpace(row.Text);

    static StopReasonPart Part(StopReasonDraft row, long seconds)
        => new()
        {
            Text = row.Project?.Name ?? row.Text.Trim(),
            Project = row.Project,
            Seconds = seconds
        };

    static bool TryParseMinutes(string text, out int minutes)
    {
        minutes = 0;
        if (text.Length == 0 || text.Any(character => !char.IsDigit(character)))
            return false;

        var parsed = int.TryParse(text, NumberStyles.None, CultureInfo.CurrentCulture, out minutes)
            || int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out minutes);
        return parsed && minutes >= 1;
    }

    static bool TryParseClock(string text, out int hour, out int minute)
    {
        hour = 0;
        minute = 0;
        var pieces = text.Split(':');
        if (pieces.Length != 2 || pieces[0].Length is < 1 or > 2 || pieces[1].Length != 2)
            return false;
        if (pieces[0].Any(character => !char.IsDigit(character)) || pieces[1].Any(character => !char.IsDigit(character)))
            return false;
        if (!int.TryParse(pieces[0], NumberStyles.None, CultureInfo.InvariantCulture, out hour))
            return false;
        if (!int.TryParse(pieces[1], NumberStyles.None, CultureInfo.InvariantCulture, out minute))
            return false;
        return hour is >= 0 and <= 23 && minute is >= 0 and <= 59;
    }

    static bool TryResolveClock(
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd,
        int hour,
        int minute,
        out DateTimeOffset instant)
    {
        var localDay = windowStart.ToLocalTime().Date;
        instant = OnDay(localDay, hour, minute);
        if (instant <= windowStart)
            instant = OnDay(localDay.AddDays(1), hour, minute);
        return instant > windowStart && instant < windowEnd;
    }

    static DateTimeOffset OnDay(DateTime day, int hour, int minute)
    {
        var local = day.AddHours(hour).AddMinutes(minute);
        return new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
    }
}
