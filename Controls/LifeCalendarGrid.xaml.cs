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
    const double GroupGap = 10;
    const double YearBandGap = 16;
    const double LabelWidth = 34;

    public const string LivedHex = "#9AA0A6";
    public const string CurrentHex = "#4B5160";
    public const string RemainingHex = "#E6E8EB";

    public LifeCalendarGrid()
    {
        InitializeComponent();
        ApplySize(LifeCalendar.DefaultExpectedYears);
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
        {
            ApplySize(LifeCalendar.DefaultExpectedYears);
            return;
        }

        ApplySize(calendar.ExpectedYears);

        var lived = new GeometryGroup();
        var current = new GeometryGroup();
        var remaining = new GeometryGroup();

        foreach (var year in calendar.Years)
        {
            foreach (var dot in year.Dots)
            {
                var square = new RectangleGeometry
                {
                    Rect = new Rect(DotLeft(dot.DotOfYear), DotTop(year.Age), Dot, Dot)
                };

                switch (dot.State)
                {
                    case LifeDotState.Lived:
                        lived.Children.Add(square);
                        break;
                    case LifeDotState.Current:
                        current.Children.Add(square);
                        break;
                    default:
                        remaining.Children.Add(square);
                        break;
                }
            }
        }

        AddDots(remaining, RemainingHex);
        AddDots(lived, LivedHex);
        AddDots(current, CurrentHex);
        AddAgeLabels(calendar.ExpectedYears);
    }

    void ApplySize(int years)
    {
        var groups = LifeCalendar.DotsPerYear / LifeCalendar.DotsPerGroup - 1;
        Width = LabelWidth + LifeCalendar.DotsPerYear * Pitch - Gap + groups * GroupGap;
        Height = years * Pitch - Gap + (years - 1) / LifeCalendar.YearsPerBand * YearBandGap;
    }

    static double DotLeft(int dot)
        => LabelWidth + dot * Pitch + dot / LifeCalendar.DotsPerGroup * GroupGap;

    static double DotTop(int age)
        => age * Pitch + age / LifeCalendar.YearsPerBand * YearBandGap;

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

    void AddAgeLabels(int years)
    {
        var brush = ColorUtil.ToBrush("#8A8F98");
        for (var age = 0; age < years; age += LifeCalendar.YearsPerBand)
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
            Canvas.SetTop(label, DotTop(age) - 3);
            Surface.Children.Add(label);
        }
    }
}
