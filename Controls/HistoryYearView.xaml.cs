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
    public const double NameWidth = 88;
    public const double TileWidth = 42;
    public const double TileHeight = 40;
    const double Gap = 4;
    const double PitchX = TileWidth + Gap;
    const double PitchY = TileHeight + Gap;
    const double HeaderHeight = 22;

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

        for (var index = 0; index < year.Weeks.Count; index++)
        {
            var start = year.Weeks[index].Start;
            if (date >= start && date <= start.AddDays(6))
                return HeaderHeight + index * PitchY;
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

        var width = NameWidth + 7 * PitchX;
        var weekHeader = Text("Week", 11, FontWeights.Normal, Ink());
        weekHeader.Width = NameWidth - 8;
        weekHeader.TextAlignment = TextAlignment.Right;
        weekHeader.Opacity = 0.7;
        Place(weekHeader, 0, 0);

        for (var column = 0; column < year.WeekdayHeaders.Count && column < 7; column++)
        {
            var header = Text(year.WeekdayHeaders[column], 11, FontWeights.Normal, Ink());
            header.Width = TileWidth;
            header.TextAlignment = TextAlignment.Center;
            header.Opacity = 0.7;
            Place(header, NameWidth + column * PitchX, 0);
        }

        for (var index = 0; index < year.Weeks.Count; index++)
            DrawWeek(year.Weeks[index], HeaderHeight + index * PitchY);

        Width = width;
        Height = HeaderHeight + year.Weeks.Count * PitchY;
        Ready?.Invoke(this, EventArgs.Empty);
    }

    void DrawWeek(HistoryCalendarWeek week, double top)
    {
        var weekHit = new Border
        {
            Width = NameWidth - 8,
            Height = TileHeight,
            CornerRadius = new CornerRadius(8),
            Background = WeekIdleBrush(),
            Tag = new HistoryWeekClick(week.Start)
        };
        weekHit.PointerEntered += (_, _) => weekHit.Background = WeekHoverBrush();
        weekHit.PointerExited += (_, _) => weekHit.Background = WeekIdleBrush();
        Place(weekHit, 0, top);

        var number = Text(string.IsNullOrEmpty(week.LifeWeekLabel) ? "—" : week.LifeWeekLabel, 13, FontWeights.SemiBold, Ink());
        number.Width = NameWidth - 16;
        number.TextAlignment = TextAlignment.Right;
        Place(number, 0, top + 10);

        for (var index = 0; index < week.Days.Count; index++)
        {
            var day = week.Days[index];
            if (day.IsOutsideMonth || day.Date is null)
                continue;

            var x = NameWidth + index * PitchX;
            var y = top;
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

            Place(hover, x, y);
        }

        if (week.IsSelected)
        {
            Place(new Rectangle
            {
                Width = 7 * PitchX - Gap + 6,
                Height = TileHeight + 6,
                RadiusX = 8,
                RadiusY = 8,
                Stroke = Brush("#1F2937"),
                StrokeThickness = 2,
                IsHitTestVisible = false
            }, NameWidth - 3, top - 3);
        }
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

    static SolidColorBrush WeekIdleBrush() => new(Color.FromArgb(22, 100, 116, 139));

    static SolidColorBrush WeekHoverBrush() => new(Color.FromArgb(56, 100, 116, 139));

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
