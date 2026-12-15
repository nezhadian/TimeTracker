using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI.Text;
using TimeTracker.Services;
using FontWeight = Windows.UI.Text.FontWeight;
using Windows.Foundation;
using Windows.UI;

namespace TimeTracker.Controls;

public sealed partial class HistoryYearView : UserControl
{
    public const double MonthWidth = 26;
    public const double NameWidth = 76;
    public const double TileWidth = 42;
    public const double TileHeight = 40;
    const double Gap = 4;
    const double PitchX = TileWidth + Gap;
    const double PitchY = TileHeight + Gap;
    const double HeaderHeight = 22;
    const double MonthJoin = 8;
    const double TilesX = MonthWidth + NameWidth;

    public static readonly DependencyProperty YearProperty = DependencyProperty.Register(
        nameof(Year),
        typeof(HistoryCalendarYear),
        typeof(HistoryYearView),
        new PropertyMetadata(null));

    public static readonly DependencyProperty RevisionProperty = DependencyProperty.Register(
        nameof(Revision),
        typeof(int),
        typeof(HistoryYearView),
        new PropertyMetadata(0, (d, _) => ((HistoryYearView)d).Redraw()));

    public static readonly DependencyProperty SelectCommandProperty = DependencyProperty.Register(
        nameof(SelectCommand),
        typeof(System.Windows.Input.ICommand),
        typeof(HistoryYearView),
        new PropertyMetadata(null));

    public static readonly DependencyProperty SelectWeekCommandProperty = DependencyProperty.Register(
        nameof(SelectWeekCommand),
        typeof(System.Windows.Input.ICommand),
        typeof(HistoryYearView),
        new PropertyMetadata(null));

    readonly Dictionary<string, SolidColorBrush> _brushes = new(StringComparer.Ordinal);

    public event EventHandler? Ready;

    public HistoryYearView()
    {
        InitializeComponent();
    }

    public HistoryCalendarYear? Year
    {
        get => (HistoryCalendarYear?)GetValue(YearProperty);
        set => SetValue(YearProperty, value);
    }

    public int Revision
    {
        get => (int)GetValue(RevisionProperty);
        set => SetValue(RevisionProperty, value);
    }

    public System.Windows.Input.ICommand? SelectCommand
    {
        get => (System.Windows.Input.ICommand?)GetValue(SelectCommandProperty);
        set => SetValue(SelectCommandProperty, value);
    }

    public System.Windows.Input.ICommand? SelectWeekCommand
    {
        get => (System.Windows.Input.ICommand?)GetValue(SelectWeekCommandProperty);
        set => SetValue(SelectWeekCommandProperty, value);
    }

    public double? GetOffset(DateOnly date)
    {
        var year = Year;
        if (year is null)
            return null;

        var tops = WeekTops(year);
        for (var index = 0; index < year.Weeks.Count; index++)
        {
            var start = year.Weeks[index].Start;
            if (date >= start && date <= start.AddDays(6))
                return tops[index];
        }

        return null;
    }

    void Redraw()
    {
        Surface.Children.Clear();
        var year = Year;
        if (year is null)
        {
            Width = 0;
            Height = 0;
            return;
        }

        var width = TilesX + 7 * PitchX;
        var weekHeader = Text("Week", 11, FontWeights.Normal, Ink());
        weekHeader.Width = NameWidth - 8;
        weekHeader.TextAlignment = TextAlignment.Right;
        weekHeader.Opacity = 0.7;
        Place(weekHeader, MonthWidth, 0);

        for (var column = 0; column < year.WeekdayHeaders.Count && column < 7; column++)
        {
            var header = Text(year.WeekdayHeaders[column], 11, FontWeights.Normal, Ink());
            header.Width = TileWidth;
            header.TextAlignment = TextAlignment.Center;
            header.Opacity = 0.7;
            Place(header, TilesX + column * PitchX, 0);
        }

        var tops = WeekTops(year);
        for (var index = 0; index < year.Weeks.Count; index++)
            DrawWeek(year.Weeks[index], tops[index]);
        DrawMonthLabels(year, tops);

        Width = width;
        Height = year.Weeks.Count == 0 ? HeaderHeight : WeekBottom(year, tops);
        Ready?.Invoke(this, EventArgs.Empty);
    }

    double[] WeekTops(HistoryCalendarYear year)
    {
        var tops = new double[year.Weeks.Count];
        var y = HeaderHeight;
        for (var index = 0; index < year.Weeks.Count; index++)
        {
            if (StartsCleanMonth(year, index))
                y += MonthJoin * 2;
            var join = SplitMonth(year.Weeks[index]) is null ? 0 : MonthJoin;
            tops[index] = y + join;
            y += TileHeight + Gap + join * 2;
        }

        return tops;
    }

    double WeekBottom(HistoryCalendarYear year, double[] tops)
    {
        if (year.Weeks.Count == 0)
            return HeaderHeight;
        var last = year.Weeks.Count - 1;
        var join = SplitMonth(year.Weeks[last]) is null ? 0 : MonthJoin;
        return tops[last] + TileHeight + join + Gap;
    }

    void DrawMonthLabels(HistoryCalendarYear year, double[] tops)
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        for (var month = 1; month <= 12; month++)
        {
            var first = -1;
            var last = -1;
            for (var index = 0; index < year.Weeks.Count; index++)
            {
                if (!year.Weeks[index].Days.Any(day => day.Date is DateOnly date && date.Month == month))
                    continue;
                if (first < 0)
                    first = index;
                last = index;
            }

            if (first < 0)
                continue;

            var name = culture.DateTimeFormat.GetMonthName(month);
            var label = Text(name, 12, FontWeights.SemiBold, Brush(ColorUtil.Palette[month - 1]));
            label.RenderTransformOrigin = new Point(0.5, 0.5);
            label.RenderTransform = new RotateTransform { Angle = -90 };
            label.Measure(new Size(400, 40));
            var top = tops[first] - (SplitMonth(year.Weeks[first]) is null ? 0 : MonthJoin);
            var lastJoin = SplitMonth(year.Weeks[last]) is null ? 0 : MonthJoin;
            var bottom = tops[last] + TileHeight + lastJoin;
            Place(label, MonthWidth / 2 - label.DesiredSize.Width / 2, (top + bottom) / 2 - label.DesiredSize.Height / 2);
        }
    }

    void DrawWeek(HistoryCalendarWeek week, double top)
    {
        var hovers = new List<Rectangle>();
        var earlierMonth = SplitMonth(week);
        var join = earlierMonth is null ? 0 : MonthJoin;
        var weekHit = new Border
        {
            Width = NameWidth - 4,
            Height = TileHeight + join * 2,
            Background = new SolidColorBrush(Color.FromArgb(1, 255, 255, 255)),
            Tag = new HistoryWeekClick(week.Start)
        };
        weekHit.PointerEntered += (_, _) =>
        {
            foreach (var hover in hovers)
                hover.Opacity = 1;
        };
        weekHit.PointerExited += (_, _) =>
        {
            foreach (var hover in hovers)
                hover.Opacity = 0;
        };
        Place(weekHit, MonthWidth, top - join);

        var number = Text(string.IsNullOrEmpty(week.LifeWeekLabel) ? "—" : week.LifeWeekLabel, 13, FontWeights.SemiBold, Ink());
        number.Width = NameWidth - 10;
        number.TextAlignment = TextAlignment.Right;
        Place(number, MonthWidth, top - join + (TileHeight + join * 2 - 18) / 2);

        for (var index = 0; index < week.Days.Count; index++)
        {
            var day = week.Days[index];
            if (day.IsOutsideMonth || day.Date is null)
                continue;

            var x = TilesX + index * PitchX;
            var y = top;
            if (earlierMonth is int month)
                y += day.Date.Value.Month == month ? -MonthJoin : MonthJoin;
            var tile = new Rectangle
            {
                Width = TileWidth,
                Height = TileHeight,
                RadiusX = 6,
                RadiusY = 6,
                Fill = Brush(day.BackColor),
                Tag = day.Date.Value
            };
            var hover = new Rectangle
            {
                Width = TileWidth,
                Height = TileHeight,
                RadiusX = 6,
                RadiusY = 6,
                Fill = new SolidColorBrush(Color.FromArgb(48, 255, 255, 255)),
                Opacity = 0,
                IsHitTestVisible = false
            };
            tile.PointerEntered += (_, _) => hover.Opacity = 1;
            tile.PointerExited += (_, _) => hover.Opacity = 0;
            Place(tile, x, y);

            if (day.ShowFill && day.FillHeight > 0)
            {
                var fill = new Border
                {
                    Width = TileWidth,
                    Height = day.FillHeight,
                    CornerRadius = new CornerRadius(6),
                    Background = Brush(day.FillColor),
                    IsHitTestVisible = false
                };
                Place(fill, x, y + TileHeight - day.FillHeight);
            }

            if (day.IsElapsed && !day.HasLog)
            {
                Place(new Line
                {
                    X1 = TileWidth,
                    Y1 = 0,
                    X2 = 0,
                    Y2 = TileHeight,
                    Stroke = Brush(day.Foreground),
                    StrokeThickness = 1,
                    IsHitTestVisible = false
                }, x, y);
            }

            var label = Text(day.Label, 12, day.IsToday ? FontWeights.Bold : FontWeights.Normal, Brush(day.Foreground));
            label.Width = TileWidth;
            label.TextAlignment = TextAlignment.Center;
            label.IsHitTestVisible = false;
            Place(label, x, y + 2);

            if (day.ShowMarkX || day.ShowTick)
            {
                var mark = Text(day.ShowTick ? "✓" : "✕", day.ShowTick ? 14 : 15, FontWeights.SemiBold, Brush(day.MarkColor));
                mark.Width = TileWidth;
                mark.TextAlignment = TextAlignment.Center;
                mark.IsHitTestVisible = false;
                Place(mark, x, y + 16);
            }

            if (day.IsSelected)
            {
                Place(new Rectangle
                {
                    Width = TileWidth,
                    Height = TileHeight,
                    RadiusX = 6,
                    RadiusY = 6,
                    Stroke = Brush(day.BorderColor),
                    StrokeThickness = 2,
                    IsHitTestVisible = false
                }, x, y);
            }

            hovers.Add(hover);
            Place(hover, x, y);
        }

        if (week.IsSelected)
        {
            Place(new Rectangle
            {
                Width = 7 * PitchX - Gap + 6,
                Height = TileHeight + join * 2 + 6,
                RadiusX = 8,
                RadiusY = 8,
                Stroke = Brush("#1F2937"),
                StrokeThickness = 2,
                IsHitTestVisible = false
            }, TilesX - 3, top - join - 3);
        }
    }

    static bool StartsCleanMonth(HistoryCalendarYear year, int index)
    {
        if (index <= 0)
            return false;

        var week = year.Weeks[index];
        if (SplitMonth(week) is not null)
            return false;

        var month = week.Days.Select(day => day.Date).OfType<DateOnly>().Select(date => date.Month).FirstOrDefault();
        if (month == 0)
            return false;

        return !year.Weeks[index - 1].Days.Any(day => day.Date is DateOnly date && date.Month == month);
    }

    static int? SplitMonth(HistoryCalendarWeek week)
    {
        DateOnly? first = null;
        DateOnly? last = null;
        foreach (var day in week.Days)
        {
            if (day.Date is not DateOnly date)
                continue;
            first ??= date;
            last = date;
        }

        if (first is null || last is null || first.Value.Month == last.Value.Month)
            return null;
        return first.Value.Month;
    }

    void Surface_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        while (source is not null && source != Surface)
        {
            if (source is FrameworkElement { Tag: HistoryWeekClick week })
            {
                if (SelectWeekCommand?.CanExecute(week.Start) == true)
                    SelectWeekCommand.Execute(week.Start);
                e.Handled = true;
                return;
            }

            if (source is FrameworkElement { Tag: DateOnly date })
            {
                if (SelectCommand?.CanExecute(date) == true)
                    SelectCommand.Execute(date);
                e.Handled = true;
                return;
            }

            source = VisualTreeHelper.GetParent(source);
        }
    }

    TextBlock Text(string value, double size, FontWeight weight, Brush? foreground)
        => new()
        {
            Text = value,
            FontSize = size,
            FontWeight = weight,
            Foreground = foreground,
            IsHitTestVisible = false
        };

    void Place(UIElement element, double x, double y)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        Surface.Children.Add(element);
    }

    Brush Ink()
    {
        if (Application.Current.Resources.TryGetValue("TextFillColorPrimaryBrush", out var value) && value is Brush brush)
            return brush;
        return Brush("#1F2937");
    }

    SolidColorBrush Brush(string hex)
    {
        if (_brushes.TryGetValue(hex, out var brush))
            return brush;

        brush = new SolidColorBrush(ColorUtil.ToColor(hex));
        _brushes[hex] = brush;
        return brush;
    }
}

public readonly record struct HistoryWeekClick(DateOnly Start);
