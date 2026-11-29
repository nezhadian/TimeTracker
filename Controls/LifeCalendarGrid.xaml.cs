using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimeTracker.Models;
using TimeTracker.Services;
using Windows.Foundation;

namespace TimeTracker.Controls;

public sealed partial class LifeCalendarGrid : UserControl
{
    public static readonly DependencyProperty CalendarProperty = DependencyProperty.Register(
        nameof(Calendar),
        typeof(LifeCalendar),
        typeof(LifeCalendarGrid),
        new PropertyMetadata(null, (d, _) => ((LifeCalendarGrid)d).Redraw()));

    const double Dot = 9;
    const double Gap = 3;
    const double Pitch = Dot + Gap;
    const double LabelWidth = 34;

    public const string LivedHex = "#2EE59D";
    public const string CurrentHex = "#3B82F6";
    public const string RemainingHex = "#E6E8EB";

    public LifeCalendarGrid()
    {
        InitializeComponent();
        Width = LabelWidth + LifeCalendar.WeeksPerYear * Pitch - Gap;
        Height = LifeCalendar.LifeExpectancyYears * Pitch - Gap;
    }

    public LifeCalendar? Calendar
    {
        get => (LifeCalendar?)GetValue(CalendarProperty);
        set => SetValue(CalendarProperty, value);
    }

    void Redraw()
    {
        Surface.Children.Clear();
        var calendar = Calendar;
        if (calendar is null)
            return;

        var lived = new GeometryGroup();
        var current = new GeometryGroup();
        var remaining = new GeometryGroup();

        foreach (var year in calendar.Years)
        {
            foreach (var week in year.Weeks)
            {
                var dot = new EllipseGeometry
                {
                    Center = new Point(LabelWidth + week.WeekOfYear * Pitch + Dot / 2, year.Age * Pitch + Dot / 2),
                    RadiusX = Dot / 2,
                    RadiusY = Dot / 2
                };

                switch (week.State)
                {
                    case LifeWeekState.Lived:
                        lived.Children.Add(dot);
                        break;
                    case LifeWeekState.Current:
                        current.Children.Add(dot);
                        break;
                    default:
                        remaining.Children.Add(dot);
                        break;
                }
            }
        }

        AddDots(remaining, RemainingHex);
        AddDots(lived, LivedHex);
        AddDots(current, CurrentHex);
        AddAgeLabels();
    }

    void AddDots(GeometryGroup dots, string hex)
    {
        if (dots.Children.Count == 0)
            return;

        Surface.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
        {
            Fill = ColorUtil.ToBrush(hex),
            Data = dots,
            IsHitTestVisible = false
        });
    }

    void AddAgeLabels()
    {
        var brush = ColorUtil.ToBrush("#8A8F98");
        for (var age = 0; age < LifeCalendar.LifeExpectancyYears; age += 10)
        {
            var label = new TextBlock
            {
                Text = age.ToString(CultureInfo.CurrentCulture),
                FontSize = 10,
                Foreground = brush,
                Width = LabelWidth - 8,
                TextAlignment = TextAlignment.Right
            };
            Canvas.SetLeft(label, 0);
            Canvas.SetTop(label, age * Pitch - 3);
            Surface.Children.Add(label);
        }
    }
}
