using CommunityToolkit.Mvvm.ComponentModel;

namespace TimeTracker.Models;

public enum HistoryEventKind
{
    Work,
    Pause,
    Break
}

public sealed partial class HistoryEvent : ObservableObject
{
    public HistoryEventKind Kind { get; init; }
    public string ProjectId { get; init; } = "";
    public string Title { get; init; } = "";
    public string Reason { get; init; } = "";
    public string Color { get; init; } = "#94A3B8";
    public DateTimeOffset Start { get; init; }
    public bool Open { get; init; }
    public bool HasReason => !string.IsNullOrWhiteSpace(Reason);
    public bool IsWork => Kind == HistoryEventKind.Work;
    public bool CanEdit => !Open && End is not null;

    [ObservableProperty]
    public partial DateTimeOffset? End { get; set; }

    [ObservableProperty]
    public partial long Seconds { get; set; }

    [ObservableProperty]
    public partial string TimeRangeText { get; set; } = "";

    [ObservableProperty]
    public partial string DurationText { get; set; } = "";

    [ObservableProperty]
    public partial string ToolTip { get; set; } = "";
}

public sealed class HistoryWeekShare
{
    public string Name { get; init; } = "";
    public string Color { get; init; } = "#2EE59D";
    public long Seconds { get; init; }
    public string ToolTip { get; init; } = "";
}

public sealed class HistoryProjectTotal
{
    public string ProjectId { get; init; } = "";
    public string Name { get; init; } = "";
    public string Color { get; init; } = "#2EE59D";
    public long Seconds { get; init; }
    public string DurationText { get; init; } = "0m";
}

public sealed class HistoryBarSegment
{
    public long Seconds { get; init; }
    public string Color { get; init; } = "#334155";
    public bool IsGap { get; init; }
    public string ToolTip { get; init; } = "";
}

public sealed partial class HistoryStopTotal : ObservableObject
{
    public string Key { get; init; } = "";
    public HistoryEventKind Kind { get; init; }
    public string Label { get; init; } = "";
    public string Color { get; init; } = "#94A3B8";

    [ObservableProperty]
    public partial long Seconds { get; set; }

    [ObservableProperty]
    public partial string DurationText { get; set; } = "";

    [ObservableProperty]
    public partial double Share { get; set; }

    [ObservableProperty]
    public partial string Detail { get; set; } = "";

    [ObservableProperty]
    public partial bool HasDetail { get; set; }

    [ObservableProperty]
    public partial int Count { get; set; }

    [ObservableProperty]
    public partial bool Open { get; set; }
}

public sealed class HistoryDayView
{
    public string DateText { get; init; } = "";
    public string SummaryText { get; init; } = "";
    public IReadOnlyList<HistoryEvent> Events { get; init; } = [];
    public IReadOnlyList<HistoryProjectTotal> Projects { get; init; } = [];
    public IReadOnlyList<HistoryBarSegment> BarSegments { get; init; } = [];
}
