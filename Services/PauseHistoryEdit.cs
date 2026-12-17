using TimeTracker.Models;

namespace TimeTracker.Services;

public static class PauseHistoryEdit
{
    public static bool TryApply(
        DayFile day,
        HistoryEventKind kind,
        string projectId,
        DateTimeOffset start,
        DateTimeOffset end,
        IReadOnlyList<StopReasonPart> parts)
    {
        if (parts.Count == 0 || end <= start)
            return false;
        if (!RemoveSource(day, kind, projectId, start, end))
            return false;

        var cursor = start;
        for (var i = 0; i < parts.Count && cursor < end; i++)
        {
            var partEnd = i == parts.Count - 1 ? end : cursor.AddSeconds(Math.Max(0, parts[i].Seconds));
            if (partEnd > end)
                partEnd = end;
            if (partEnd <= cursor)
                continue;

            if (parts[i].Project is { } project)
            {
                day.Slices.Add(new WorkSlice
                {
                    ProjectId = project.Id,
                    Name = project.Name,
                    Color = project.Color,
                    Start = cursor,
                    End = partEnd,
                    Seconds = TimeMath.SecondsBetween(cursor, partEnd)
                });
            }
            else
            {
                day.Stops.Add(new StopEntry
                {
                    Kind = "pause",
                    Reason = parts[i].Text.Trim(),
                    Start = cursor,
                    End = partEnd,
                    Seconds = TimeMath.SecondsBetween(cursor, partEnd)
                });
            }

            cursor = partEnd;
        }

        return true;
    }

    static bool RemoveSource(DayFile day, HistoryEventKind kind, string projectId, DateTimeOffset start, DateTimeOffset end)
    {
        switch (kind)
        {
            case HistoryEventKind.Work:
            {
                var index = day.Slices.FindIndex(slice =>
                    !slice.Open
                    && slice.Start == start
                    && slice.End == end
                    && slice.ProjectId == projectId);
                if (index < 0)
                    return false;
                day.Slices.RemoveAt(index);
                return true;
            }
            case HistoryEventKind.Pause:
            {
                var index = day.Stops.FindIndex(stop =>
                    !stop.Open
                    && !IsBreak(stop.Kind)
                    && stop.Start == start
                    && stop.End == end);
                if (index < 0)
                    return false;
                day.Stops.RemoveAt(index);
                return true;
            }
            case HistoryEventKind.Break:
            {
                var stops = day.Stops.RemoveAll(stop =>
                    !stop.Open
                    && IsBreak(stop.Kind)
                    && stop.Start == start
                    && stop.End == end);
                var breaks = day.Breaks.RemoveAll(entry =>
                    !entry.Open
                    && entry.Start == start
                    && entry.End == end);
                return stops + breaks > 0;
            }
            default:
                return false;
        }
    }

    static bool IsBreak(string? kind)
        => string.Equals(kind, "break", StringComparison.OrdinalIgnoreCase);
}
