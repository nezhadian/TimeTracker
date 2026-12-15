using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimeTracker.Controls;
using TimeTracker.Services;
using TimeTracker.ViewModels;

namespace TimeTracker;

public sealed partial class MainWindow : Window
{
    readonly MainViewModel _viewModel;
    readonly Microsoft.UI.Xaml.DispatcherTimer _timer;
    Microsoft.UI.Dispatching.DispatcherQueueTimer? _historyScrollTimer;
    int _historyScrollAttempts;
    int _historyScrollStable;
    bool _scrollHistory;

    public MainWindow(MainViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        WindowHelper.Configure(this, 1280, 820, 1100, 700);
        Root.DataContext = viewModel;
        if (Nav.MenuItems.Count > 0)
            Nav.SelectedItem = Nav.MenuItems[0];
        _timer = new Microsoft.UI.Xaml.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => _viewModel.Tick();

        var started = false;
        Activated += (_, _) =>
        {
            if (_viewModel.DialogXamlRoot is null)
                _viewModel.DialogXamlRoot = Root.XamlRoot;
            if (started)
                return;
            started = true;
            _viewModel.Start();
            _timer.Start();
        };

        Closed += (_, _) =>
        {
            _timer.Stop();
            _viewModel.Flush();
        };
    }

    void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var tag = (args.SelectedItem as NavigationViewItem)?.Tag as string;
        var showHistory = tag == "history";
        if (showHistory)
            BeginHistoryScroll();
        else
            StopHistoryScroll();

        _viewModel.ShowHistory = showHistory;
        _viewModel.ShowLifeCalendar = tag == "life";
        if (showHistory)
            HistoryTimelineScroll.ChangeView(0, 0, null, disableAnimation: true);
    }

    void HistoryYearGrid_Ready(object sender, EventArgs e)
    {
        if (!_scrollHistory)
            return;

        _historyScrollAttempts = 0;
        _historyScrollStable = 0;
        _historyScrollTimer?.Start();
        ScrollHistoryToToday();
    }

    void BeginHistoryScroll()
    {
        _historyScrollAttempts = 0;
        _historyScrollStable = 0;
        _scrollHistory = true;
        if (_historyScrollTimer is null)
        {
            _historyScrollTimer = DispatcherQueue.CreateTimer();
            _historyScrollTimer.Interval = TimeSpan.FromMilliseconds(32);
            _historyScrollTimer.IsRepeating = true;
            _historyScrollTimer.Tick += (_, _) => ScrollHistoryToToday();
        }

        _historyScrollTimer.Start();
    }

    void StopHistoryScroll()
    {
        _scrollHistory = false;
        _historyScrollTimer?.Stop();
    }

    void ScrollHistoryToToday()
    {
        if (!_scrollHistory || !_viewModel.ShowHistory)
        {
            _historyScrollTimer?.Stop();
            return;
        }

        if (_viewModel.HistoryScrollDate is not DateOnly target)
        {
            if (++_historyScrollAttempts > 45)
                StopHistoryScroll();
            return;
        }

        HistoryYearGrid.UpdateLayout();
        HistoryCalendarScroll.UpdateLayout();
        var offset = HistoryYearGrid.GetOffset(target);
        var viewport = HistoryCalendarScroll.ViewportHeight;
        var extent = HistoryCalendarScroll.ExtentHeight;
        if (offset is null || viewport <= 1 || HistoryYearGrid.ActualHeight <= 1 || extent + 1 < HistoryYearGrid.ActualHeight)
        {
            if (++_historyScrollAttempts > 45)
                StopHistoryScroll();
            return;
        }

        var desired = Math.Max(0, offset.Value - (viewport - HistoryYearView.TileHeight) / 2);
        var scrollable = HistoryCalendarScroll.ScrollableHeight;
        if (scrollable <= 0 && desired > 1)
        {
            if (++_historyScrollAttempts > 45)
                StopHistoryScroll();
            return;
        }

        var y = Math.Min(desired, Math.Max(0, scrollable));
        if (Math.Abs(HistoryCalendarScroll.VerticalOffset - y) < 4)
        {
            if (++_historyScrollStable >= 2)
                StopHistoryScroll();
            return;
        }

        _historyScrollStable = 0;
        HistoryCalendarScroll.ChangeView(null, y, null, disableAnimation: true);
        if (++_historyScrollAttempts > 45)
            StopHistoryScroll();
    }

    void HistoryLogTabs_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        var tag = (sender.SelectedItem as SelectorBarItem)?.Tag as string;
        _viewModel.ShowStopHistory = tag == "stops";
    }

    void EndSession_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.EndSessionCommand.IsRunning)
            return;
        if (_viewModel.EndSessionCommand.CanExecute(null))
            _ = _viewModel.EndSessionCommand.ExecuteAsync(null);
    }

    void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.OpenSettingsCommand.CanExecute(null))
            _ = _viewModel.OpenSettingsCommand.ExecuteAsync(null);
    }

    void RemoveBreakReason_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string reason })
            return;
        if (_viewModel.RemoveSavedBreakReasonCommand.CanExecute(reason))
            _viewModel.RemoveSavedBreakReasonCommand.Execute(reason);
    }
}