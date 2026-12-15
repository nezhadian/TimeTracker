using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using TimeTracker.Models;
using FontWeight = Windows.UI.Text.FontWeight;

namespace TimeTracker.Services;

public readonly record struct HistoryDayLog(long WorkSeconds, double GoalHours, bool HasActivity = false);

public sealed class HistoryCalendarYear
{
    public int Year { get; init; }
    public bool CanGoPrevious { get; init; }
    public bool CanGoNext { get; init; }
    public IReadOnlyList<string> WeekdayHeaders { get; init; } = [];
    public IReadOnlyList<HistoryCalendarMonth> Months { get; init; } = [];
}

public sealed class HistoryCalendarMonth
{
    public string Name { get; init; } = "";
    public string Color { get; init; } = "#64748B";
    public IReadOnlyList<string> WeekdayHeaders { get; init; } = [];
    public IReadOnlyList<HistoryCalendarWeek> Weeks { get; init; } = [];
    public IReadOnlyList<HistoryCalendarDay> Days { get; init; } = [];
}

public sealed class HistoryCalendarWeek
{
    public IReadOnlyList<HistoryCalendarDay> Days { get; init; } = [];
}

public sealed partial class HistoryCalendarDay : ObservableObject
{
    public const double TileWidth = 42;
    public const double TileHeight = 40;

    public DateOnly? Date { get; init; }
    public bool IsOutsideMonth { get; init; }
    public bool IsInMonth => !IsOutsideMonth;
    public string Label { get; init; } = "";
    public string Color { get; init; } = "#64748B";

    [ObservableProperty]
    private string _accessibleName = "";

    [ObservableProperty]
    private bool _isToday;

    [ObservableProperty]
    private bool _hasLog;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private string _foreground = "#1F2937";

    [ObservableProperty]
    private string _backColor = "#D1D5DB";

    [ObservableProperty]
    private string _fillColor = "#64748B";

    [ObservableProperty]
    private double _fillRatio;

    [ObservableProperty]
    private bool _showFill;

    [ObservableProperty]
    private bool _showMarkX;

    [ObservableProperty]
    private bool _showTick;

    [ObservableProperty]
    private string _markColor = "#64748B";

    [ObservableProperty]
    private string _borderColor = "#64748B";

    public double FillHeight => FillRatio * TileHeight;

    public CornerRadius FillCornerRadius =>
        FillRatio >= 0.999 ? new CornerRadius(6) : new CornerRadius(0, 0, 6, 6);

    public bool IsElapsed { get; private set; }

    public FontWeight DayFontWeight => IsToday ? FontWeights.Bold : FontWeights.Normal;

    public bool SetAppearance(
        DateOnly today,
        HistoryDayLog? log,
        int accuracySeconds,
        double fallbackGoalHours,
        DateOnly? selected,
        CultureInfo culture)
    {
        if (Date is not DateOnly date)
            return false;

        var work = log?.WorkSeconds ?? 0;
        var monthColor = Color;
        string back;
        string foreground;
        string mark;
        double ratio = 0;
        var showFill = false;
        var showX = false;
        var showTick = false;
        string status;

        if (date > today)
        {
            back = HistoryCalendarBuilder.Unsaturated(monthColor);
            foreground = HistoryCalendarBuilder.TextColor(back);
            mark = monthColor;
            status = "";
        }
        else if (work < accuracySeconds && (work > 0 || log?.HasActivity == true))
        {
            back = HistoryCalendarBuilder.Disabled(monthColor);
            foreground = HistoryCalendarBuilder.DisabledInk(monthColor);
            mark = foreground;
            showX = true;
            status = work > 0 ? "Under time accuracy" : "No work logged";
        }
        else if (work <= 0)
        {
            back = HistoryCalendarBuilder.Disabled(monthColor);
            foreground = HistoryCalendarBuilder.DisabledInk(monthColor);
            mark = foreground;
            status = "No work logged";
        }
        else
        {
            var goalHours = log!.Value.GoalHours > 0 ? log.Value.GoalHours : fallbackGoalHours;
            var goalSeconds = goalHours * 3600d;
            var raw = goalSeconds > 0 ? work / goalSeconds : 1d;
            showTick = goalSeconds <= 0 || work > goalSeconds;
            ratio = Quantize(showTick ? 1d : Math.Min(1d, raw));
            showFill = ratio > 0;
            back = HistoryCalendarBuilder.GlassColor;
            mark = HistoryCalendarBuilder.TextColor(monthColor);
            foreground = ratio >= 0.8 ? mark : HistoryCalendarBuilder.EmptyDayText;
            status = showTick
                ? "Over the daily goal"
                : string.Format(culture, "{0:P0} of the daily goal", Math.Min(1d, raw));
        }

        var border = ratio >= 0.999 ? HistoryCalendarBuilder.TextColor(monthColor) : monthColor;
        var elapsed = date < today;
        var selectedDay = selected == date;
        var todayDay = date == today;
        var hasLog = log is not null;
        var accessible = string.IsNullOrEmpty(status)
            ? date.ToString("D", culture)
            : date.ToString("D", culture) + ", " + status;
        if (BackColor == back
            && Foreground == foreground
            && FillColor == monthColor
            && MarkColor == mark
            && BorderColor == border
            && FillRatio == ratio
            && ShowFill == showFill
            && ShowMarkX == showX
            && ShowTick == showTick
            && IsSelected == selectedDay
            && IsToday == todayDay
            && IsElapsed == elapsed
            && HasLog == hasLog
            && AccessibleName == accessible)
            return false;

        BackColor = back;
        Foreground = foreground;
        FillColor = monthColor;
        MarkColor = mark;
        BorderColor = border;
        FillRatio = ratio;
        ShowFill = showFill;
        ShowMarkX = showX;
        ShowTick = showTick;
        AccessibleName = accessible;
        IsToday = todayDay;
        HasLog = hasLog;
        IsElapsed = elapsed;
        IsSelected = selectedDay;
        return true;
    }

    partial void OnIsTodayChanged(bool value) => OnPropertyChanged(nameof(DayFontWeight));

    partial void OnFillRatioChanged(double value)
    {
        OnPropertyChanged(nameof(FillHeight));
        OnPropertyChanged(nameof(FillCornerRadius));
    }

    static double Quantize(double ratio)
    {
        if (ratio <= 0)
            return 0;
        var pixels = Math.Round(ratio * TileHeight, MidpointRounding.AwayFromZero);
        if (pixels < 1)
            pixels = 1;
        if (pixels > TileHeight)
            pixels = TileHeight;
        return pixels / TileHeight;
    }
}

public static class HistoryCalendarBuilder
{
    public const string EmptyDayText = "#1F2937";
    public const string GlassColor = "#E8ECF1";

    public static IReadOnlyList<int> AvailableYears(IEnumerable<DateOnly> loggedDays, int currentYear)
    {
        var years = new SortedSet<int> { currentYear };
        foreach (var day in loggedDays)
            years.Add(day.Year);
        return years.ToList();
    }

    public static int Step(IReadOnlyList<int> years, int year, int delta)
    {
        if (years.Count == 0)
            return year;

        var index = -1;
        for (var i = 0; i < years.Count; i++)
        {
            if (years[i] == year)
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            index = 0;
            for (var i = 0; i < years.Count; i++)
            {
                if (years[i] <= year)
                    index = i;
            }
        }

        var next = index + delta;
        if (next < 0)
            next = 0;
        if (next >= years.Count)
            next = years.Count - 1;
        return years[next];
    }

    public static int DisplayYear(IReadOnlyList<int> years, DateOnly date)
    {
        if (years.Count == 0)
            return date.Year;

        foreach (var year in years)
        {
            if (year == date.Year)
                return year;
        }

        var best = years[0];
        var bestDistance = Math.Abs(best - date.Year);
        for (var i = 1; i < years.Count; i++)
        {
            var distance = Math.Abs(years[i] - date.Year);
            if (distance < bestDistance || (distance == bestDistance && years[i] > best))
            {
                best = years[i];
                bestDistance = distance;
            }
        }

        return best;
    }

    public static long WorkedSeconds(DayFile day, DateTimeOffset now)
    {
        long total = 0;
        foreach (var slice in day.Slices)
        {
            var seconds = slice.Seconds;
            if (slice.Open)
                seconds = Math.Max(seconds, TimeMath.SecondsBetween(slice.Start, slice.End ?? now));
            if (seconds > 0)
                total += seconds;
        }

        return total;
    }

    public static HistoryCalendarYear Build(
        int year,
        DateOnly today,
        DateOnly? selected,
        IReadOnlyDictionary<DateOnly, HistoryDayLog> logs,
        int accuracySeconds,
        double fallbackGoalHours,
        IReadOnlyList<int> availableYears,
        CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        var headers = WeekdayHeaders(culture);
        var months = new List<HistoryCalendarMonth>(12);
        for (var month = 1; month <= 12; month++)
        {
            var first = new DateOnly(year, month, 1);
            var last = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
            var gridStart = SaturdayOnOrBefore(first);
            var gridEnd = FridayOnOrAfter(last);
            var weeks = new List<HistoryCalendarWeek>();
            var flat = new List<HistoryCalendarDay>();
            for (var cursor = gridStart; cursor <= gridEnd; cursor = cursor.AddDays(7))
            {
                var days = new List<HistoryCalendarDay>(7);
                for (var offset = 0; offset < 7; offset++)
                {
                    var date = cursor.AddDays(offset);
                    if (date.Month == month && date.Year == year)
                        days.Add(CreateDay(date, today, selected, logs, accuracySeconds, fallbackGoalHours, culture));
                    else
                        days.Add(new HistoryCalendarDay { IsOutsideMonth = true });
                }

                weeks.Add(new HistoryCalendarWeek { Days = days });
                flat.AddRange(days);
            }

            months.Add(new HistoryCalendarMonth
            {
                Name = culture.DateTimeFormat.GetMonthName(month),
                Color = ColorUtil.Palette[month - 1],
                WeekdayHeaders = headers,
                Weeks = weeks,
                Days = flat
            });
        }

        var index = -1;
        for (var i = 0; i < availableYears.Count; i++)
        {
            if (availableYears[i] == year)
            {
                index = i;
                break;
            }
        }

        return new HistoryCalendarYear
        {
            Year = year,
            CanGoPrevious = index > 0,
            CanGoNext = index >= 0 && index < availableYears.Count - 1,
            WeekdayHeaders = headers,
            Months = months
        };
    }

    public static string Unsaturated(string hex)
    {
        var color = ColorUtil.ToColor(hex);
        RgbToHsl(color.R, color.G, color.B, out var hue, out _, out _);
        return HslToHex(hue, 0.28, 0.9);
    }

    public static string Disabled(string hex)
    {
        var color = ColorUtil.ToColor(hex);
        RgbToHsl(color.R, color.G, color.B, out var hue, out _, out _);
        return HslToHex(hue, 0.06, 0.94);
    }

    public static string DisabledInk(string hex)
    {
        var color = ColorUtil.ToColor(hex);
        RgbToHsl(color.R, color.G, color.B, out var hue, out _, out _);
        return HslToHex(hue, 0.12, 0.62);
    }

    public static string TextColor(string hex)
    {
        var color = ColorUtil.ToColor(hex);
        return Luminance(color) > 0.5 ? "#000000" : "#FFFFFF";
    }

    static HistoryCalendarDay CreateDay(
        DateOnly date,
        DateOnly today,
        DateOnly? selected,
        IReadOnlyDictionary<DateOnly, HistoryDayLog> logs,
        int accuracySeconds,
        double fallbackGoalHours,
        CultureInfo culture)
    {
        var day = new HistoryCalendarDay
        {
            Date = date,
            Label = date.Day.ToString(culture),
            Color = ColorUtil.Palette[date.Month - 1]
        };
        HistoryDayLog? log = logs.TryGetValue(date, out var found) ? found : null;
        day.SetAppearance(today, log, accuracySeconds, fallbackGoalHours, selected, culture);
        return day;
    }

    static IReadOnlyList<string> WeekdayHeaders(CultureInfo culture)
    {
        var names = culture.DateTimeFormat.ShortestDayNames;
        return
        [
            names[(int)DayOfWeek.Saturday],
            names[(int)DayOfWeek.Sunday],
            names[(int)DayOfWeek.Monday],
            names[(int)DayOfWeek.Tuesday],
            names[(int)DayOfWeek.Wednesday],
            names[(int)DayOfWeek.Thursday],
            names[(int)DayOfWeek.Friday]
        ];
    }

    static DateOnly SaturdayOnOrBefore(DateOnly date)
    {
        var daysSinceSaturday = ((int)date.DayOfWeek - (int)DayOfWeek.Saturday + 7) % 7;
        return date.AddDays(-daysSinceSaturday);
    }

    static DateOnly FridayOnOrAfter(DateOnly date)
    {
        var daysUntilFriday = ((int)DayOfWeek.Friday - (int)date.DayOfWeek + 7) % 7;
        return date.AddDays(daysUntilFriday);
    }

    static void RgbToHsl(byte red, byte green, byte blue, out double hue, out double saturation, out double lightness)
    {
        var r = red / 255d;
        var g = green / 255d;
        var b = blue / 255d;
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        lightness = (max + min) / 2d;
        if (Math.Abs(max - min) < 0.00001)
        {
            hue = 0;
            saturation = 0;
            return;
        }

        var delta = max - min;
        saturation = lightness > 0.5 ? delta / (2d - max - min) : delta / (max + min);
        if (Math.Abs(max - r) < 0.00001)
            hue = ((g - b) / delta) + (g < b ? 6 : 0);
        else if (Math.Abs(max - g) < 0.00001)
            hue = ((b - r) / delta) + 2;
        else
            hue = ((r - g) / delta) + 4;
        hue /= 6d;
    }

    static string HslToHex(double hue, double saturation, double lightness)
    {
        double r, g, b;
        if (saturation <= 0)
        {
            r = g = b = lightness;
        }
        else
        {
            var q = lightness < 0.5
                ? lightness * (1d + saturation)
                : lightness + saturation - lightness * saturation;
            var p = 2d * lightness - q;
            r = Hue(p, q, hue + 1d / 3d);
            g = Hue(p, q, hue);
            b = Hue(p, q, hue - 1d / 3d);
        }

        return string.Format(
            CultureInfo.InvariantCulture,
            "#{0:X2}{1:X2}{2:X2}",
            ToByte(r),
            ToByte(g),
            ToByte(b));
    }

    static double Hue(double p, double q, double t)
    {
        if (t < 0)
            t += 1;
        if (t > 1)
            t -= 1;
        if (t < 1d / 6d)
            return p + (q - p) * 6d * t;
        if (t < 0.5)
            return q;
        if (t < 2d / 3d)
            return p + (q - p) * (2d / 3d - t) * 6d;
        return p;
    }

    static int ToByte(double channel)
        => (int)Math.Clamp(Math.Round(channel * 255d, MidpointRounding.AwayFromZero), 0, 255);

    public static bool TryReadLog(ReadOnlySpan<byte> json, double fallbackGoalHours, out HistoryDayLog log)
    {
        log = default;
        try
        {
            var reader = new Utf8JsonReader(json);
            long work = 0;
            var goal = fallbackGoalHours;
            var hasActivity = false;
            while (reader.Read())
            {
                if (reader.TokenType != JsonTokenType.PropertyName || reader.CurrentDepth != 1)
                    continue;

                if (reader.ValueTextEquals("slices"u8) || reader.ValueTextEquals("stops"u8) || reader.ValueTextEquals("breaks"u8))
                {
                    if (!reader.Read())
                        break;
                    if (ArrayHasElement(ref reader))
                        hasActivity = true;
                }
                else if (reader.ValueTextEquals("totals"u8))
                {
                    if (!reader.Read())
                        break;
                    ReadTotals(ref reader, ref work, ref goal, fallbackGoalHours);
                }
                else if (reader.Read() && reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
                {
                    reader.Skip();
                }
            }

            if (work > 0)
                hasActivity = true;
            log = new HistoryDayLog(work, goal > 0 ? goal : fallbackGoalHours, hasActivity);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    static bool ArrayHasElement(ref Utf8JsonReader reader)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            if (reader.TokenType is JsonTokenType.StartObject)
                reader.Skip();
            return false;
        }

        if (!reader.Read() || reader.TokenType == JsonTokenType.EndArray)
            return false;

        while (reader.TokenType != JsonTokenType.EndArray)
        {
            reader.Skip();
            if (!reader.Read())
                return true;
        }

        return true;
    }

    static void ReadTotals(ref Utf8JsonReader reader, ref long work, ref double goal, double fallbackGoalHours)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            if (reader.TokenType is JsonTokenType.StartArray)
                reader.Skip();
            return;
        }

        while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        {
            if (reader.TokenType != JsonTokenType.PropertyName)
                continue;

            var workSeconds = reader.ValueTextEquals("workSeconds"u8);
            var goalHours = reader.ValueTextEquals("dailyGoalHours"u8);
            if (!reader.Read())
                return;

            if (workSeconds && reader.TokenType == JsonTokenType.Number && reader.TryGetInt64(out var seconds))
                work = seconds;
            else if (goalHours && reader.TokenType == JsonTokenType.Number && reader.TryGetDouble(out var hours))
                goal = hours > 0 ? hours : fallbackGoalHours;
            else if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
                reader.Skip();
        }
    }

    static double Luminance(Windows.UI.Color color)
    {
        static double Channel(byte component)
        {
            var s = component / 255d;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(color.R) + 0.7152 * Channel(color.G) + 0.0722 * Channel(color.B);
    }
}
