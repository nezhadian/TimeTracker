namespace TimeTracker.Models;

public readonly record struct LifeCalendarProfile(DateOnly DateOfBirth, int ExpectedYears);

public enum LifeDotState
{
    Lived,
    Current,
    Remaining
}

public sealed class LifeDot
{
    public int Index { get; init; }
    public int Age { get; init; }
    public int DotOfYear { get; init; }
    public DateOnly Start { get; init; }
    public LifeDotState State { get; init; }
}

public sealed class LifeYear
{
    public int Age { get; init; }
    public IReadOnlyList<LifeDot> Dots { get; init; } = [];
}

public sealed class LifeCalendar
{
    public const int DotsPerYear = 48;
    public const int DotsPerGroup = 12;
    public const int YearsPerBand = 5;
    public const int DefaultExpectedYears = 120;
    public const int MinExpectedYears = 1;
    public const int MaxExpectedYears = 150;

    public DateOnly BirthDate { get; init; }
    public DateOnly Today { get; init; }
    public int ExpectedYears { get; init; } = DefaultExpectedYears;
    public int AgeYears { get; init; }
    public int DotsLived { get; init; }
    public int CurrentDotIndex { get; init; } = -1;
    public IReadOnlyList<LifeYear> Years { get; init; } = [];

    public int TotalDots => DotsPerYear * ExpectedYears;
    public int YearsLived => DotsLived / DotsPerYear;
    public int DotsIntoYear => DotsLived % DotsPerYear;
    public int DotsAhead => Math.Max(0, TotalDots - DotsLived);
    public bool IsComplete => DotsLived >= TotalDots;
    public double PercentLived => DotsLived / (double)TotalDots;

    public static int ClampExpectedYears(int years)
        => years < MinExpectedYears || years > MaxExpectedYears ? DefaultExpectedYears : years;
}
