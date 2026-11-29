namespace TimeTracker.Models;

public enum LifeWeekState
{
    Lived,
    Current,
    Remaining
}

public sealed class LifeWeek
{
    public int Index { get; init; }
    public int Age { get; init; }
    public int WeekOfYear { get; init; }
    public DateOnly Start { get; init; }
    public LifeWeekState State { get; init; }
}

public sealed class LifeYear
{
    public int Age { get; init; }
    public IReadOnlyList<LifeWeek> Weeks { get; init; } = [];
}

public sealed class LifeCalendar
{
    public const int WeeksPerYear = 52;
    public const int LifeExpectancyYears = 90;
    public const int TotalWeeks = WeeksPerYear * LifeExpectancyYears;

    public DateOnly BirthDate { get; init; }
    public DateOnly Today { get; init; }
    public int AgeYears { get; init; }
    public int WeeksLived { get; init; }
    public int CurrentWeekIndex { get; init; } = -1;
    public IReadOnlyList<LifeYear> Years { get; init; } = [];

    public int YearsLived => WeeksLived / WeeksPerYear;
    public int WeeksIntoYear => WeeksLived % WeeksPerYear;
    public int WeeksAhead => Math.Max(0, TotalWeeks - WeeksLived);
    public bool IsComplete => WeeksLived >= TotalWeeks;
    public double PercentLived => WeeksLived / (double)TotalWeeks;
}
