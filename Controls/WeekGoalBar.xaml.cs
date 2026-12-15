using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TimeTracker.Models;
using TimeTracker.Services;

namespace TimeTracker.Controls;

public sealed partial class WeekGoalBar : UserControl
{
    public static readonly DependencyProperty SharesProperty = DependencyProperty.Register(
        nameof(Shares),
        typeof(object),
        typeof(WeekGoalBar),
        new PropertyMetadata(null, (d, _) => ((WeekGoalBar)d).Redraw()));

    public static readonly DependencyProperty GoalSecondsProperty = DependencyProperty.Register(
        nameof(GoalSeconds),
        typeof(long),
        typeof(WeekGoalBar),
        new PropertyMetadata(0L, (d, _) => ((WeekGoalBar)d).Redraw()));

    public WeekGoalBar()
    {
        InitializeComponent();
        SizeChanged += (_, _) => Redraw();
    }

    public object? Shares
    {
        get => GetValue(SharesProperty);
        set => SetValue(SharesProperty, value);
    }

    public long GoalSeconds
    {
        get => (long)GetValue(GoalSecondsProperty);
        set => SetValue(GoalSecondsProperty, value);
    }

    void Redraw()
    {
        Surface.Children.Clear();
        var width = Track.ActualWidth;
        var height = Track.ActualHeight;
        if (width <= 1 || height <= 1)
            return;

        var shares = (Shares as IEnumerable<HistoryWeekShare>)?.Where(item => item.Seconds > 0).ToList();
        if (shares is null || shares.Count == 0)
            return;

        var goal = GoalSeconds > 0 ? GoalSeconds : shares.Sum(item => item.Seconds);
        if (goal <= 0)
            return;

        var total = shares.Sum(item => item.Seconds);
        var scale = total > goal ? goal / (double)total : 1d;
        var x = 0d;
        foreach (var share in shares)
        {
            var segment = width * (share.Seconds * scale / goal);
            if (segment <= 0)
                continue;

            var right = x + segment;
            var block = new Border
            {
                Width = segment,
                Height = height,
                Background = ColorUtil.ToBrush(share.Color),
                CornerRadius = new CornerRadius(
                    x <= 0.5 ? 8 : 0,
                    right >= width - 0.5 ? 8 : 0,
                    right >= width - 0.5 ? 8 : 0,
                    x <= 0.5 ? 8 : 0),
                IsHitTestVisible = true
            };
            if (!string.IsNullOrWhiteSpace(share.ToolTip))
                ToolTipService.SetToolTip(block, share.ToolTip);
            Canvas.SetLeft(block, x);
            Canvas.SetTop(block, 0);
            Surface.Children.Add(block);
            x = right;
        }
    }
}
