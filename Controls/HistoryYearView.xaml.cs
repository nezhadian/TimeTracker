using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI.Text;
using TimeTracker.Services;
using FontWeight = Windows.UI.Text.FontWeight;
using Windows.Foundation;

namespace TimeTracker.Controls;

public sealed partial class HistoryYearView : UserControl
{
    public const double NameWidth = 108;
    public const double TileWidth = 42;
    public const double TileHeight = 40;
    const double Gap = 4;
    const double PitchX = TileWidth + Gap;
    const double PitchY = TileHeight + Gap;
    const double HeaderHeight = 22;
    const double MonthGap = 8;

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

    public double? GetOffset(DateOnly date)
    {
        var year = Year;
        if (year is null || date.Year != year.Year || date.Month is < 1 or > 12)
            return null;

        var month = year.Months[date.Month - 1];
        var index = -1;
        for (var i = 0; i < month.Days.Count; i++)
        {
            if (month.Days[i].Date == date)
            {
                index = i;
                break;
            }
        }

        if (index < 0)
            return null;

        return TopOf(year, date.Month - 1) + (index / 7) * PitchY;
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
        for (var column = 0; column < year.WeekdayHeaders.Count && column < 7; column++)
        {
            var header = Text(year.WeekdayHeaders[column], 11, FontWeights.Normal, null);
            header.Width = TileWidth;
            header.TextAlignment = TextAlignment.Center;
            header.Opacity = 0.7;
            Place(header, NameWidth + column * PitchX, 0);
        }

        for (var monthIndex = 0; monthIndex < year.Months.Count; monthIndex++)
            DrawMonth(year.Months[monthIndex], TopOf(year, monthIndex));

        Width = width;
        Height = year.Months.Count == 0 ? HeaderHeight : TopOf(year, year.Months.Count) - MonthGap;
        Ready?.Invoke(this, EventArgs.Empty);
    }

    void DrawMonth(HistoryCalendarMonth month, double top)
    {
        var rows = month.Days.Count / 7;
        var blockHeight = Math.Max(PitchY, rows * PitchY);
        var name = Text(month.Name, 14, FontWeights.SemiBold, Brush(month.Color));
        name.Width = NameWidth - 8;
        name.TextWrapping = TextWrapping.Wrap;
        name.Measure(new Size(NameWidth - 8, 400));
        Place(name, 0, top + Math.Max(0, (blockHeight - name.DesiredSize.Height) / 2));

        for (var index = 0; index < month.Days.Count; index++)
        {
            var day = month.Days[index];
            if (day.IsOutsideMonth || day.Date is null)
                continue;

            var x = NameWidth + (index % 7) * PitchX;
            var y = top + (index / 7) * PitchY;
            var tile = new Rectangle
            {
                Width = TileWidth,
                Height = TileHeight,
                RadiusX = 6,
                RadiusY = 6,
                Fill = Brush(day.BackColor),
                Tag = day.Date.Value
            };
            Place(tile, x, y);

            if (day.ShowFill && day.FillHeight > 0)
            {
                var full = day.FillHeight >= TileHeight - 0.5;
                var fill = new Rectangle
                {
                    Width = TileWidth,
                    Height = day.FillHeight,
                    RadiusX = full ? 6 : 0,
                    RadiusY = full ? 6 : 0,
                    Fill = Brush(day.FillColor),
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
        }
    }

    void Surface_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        while (source is not null && source != Surface)
        {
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

    static double TopOf(HistoryCalendarYear year, int monthIndex)
    {
        var y = HeaderHeight;
        var last = Math.Min(monthIndex, year.Months.Count);
        for (var i = 0; i < last; i++)
            y += Math.Max(1, year.Months[i].Days.Count / 7) * PitchY + MonthGap;
        return y;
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

    SolidColorBrush Brush(string hex)
    {
        if (_brushes.TryGetValue(hex, out var brush))
            return brush;

        brush = new SolidColorBrush(ColorUtil.ToColor(hex));
        _brushes[hex] = brush;
        return brush;
    }
}
