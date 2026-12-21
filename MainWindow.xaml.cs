using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using TimeTracker.Controls;
using TimeTracker.Models;
using TimeTracker.Services;
using TimeTracker.ViewModels;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace TimeTracker;

public sealed partial class MainWindow : Window
{
    readonly MainViewModel _viewModel;
    readonly Microsoft.UI.Xaml.DispatcherTimer _timer;
    Microsoft.UI.Dispatching.DispatcherQueueTimer? _historyScrollTimer;
    int _historyScrollAttempts;
    int _historyScrollStable;
    bool _scrollHistory;
    Flyout? _swatchFlyout;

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
        Activated += (_, args) =>
        {
            if (_viewModel.DialogXamlRoot is null)
                _viewModel.DialogXamlRoot = Root.XamlRoot;
            if (!started)
            {
                started = true;
                _viewModel.Start();
                _timer.Start();
                return;
            }

            if (args.WindowActivationState != WindowActivationState.Deactivated && _viewModel.ShowDashboard)
                _viewModel.RefreshDashboard();
        };

        Closed += (_, _) =>
        {
            if (_viewModel.ShowProjects)
                _viewModel.SaveProjectDrafts();
            _viewModel.FlushJournal();
            _timer.Stop();
            _viewModel.Flush();
        };
    }

    void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var tag = (args.SelectedItem as NavigationViewItem)?.Tag as string;
        if (_viewModel.ShowProjects && tag != "projects")
            _viewModel.SaveProjectDrafts();

        if (tag == "history")
            BeginHistoryScroll();
        else
            StopHistoryScroll();

        _viewModel.ShowPage(tag);
    }

    void Projects_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in Nav.MenuItems)
        {
            if (item is NavigationViewItem navItem && navItem.Tag as string == "projects")
            {
                Nav.SelectedItem = navItem;
                return;
            }
        }
    }

    List<string>? _projectOrderBeforeDrag;

    void ProjectList_DragItemsStarting(object sender, DragItemsStartingEventArgs args)
    {
        _ = sender;
        _ = args;
        _projectOrderBeforeDrag = _viewModel.ProjectEditor.Projects.Select(project => project.Id).ToList();
    }

    void ProjectList_DragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
    {
        _ = sender;
        _ = args;
        var order = _viewModel.ProjectEditor.Projects.Select(project => project.Id).ToList();
        if (_projectOrderBeforeDrag is not null && order.SequenceEqual(_projectOrderBeforeDrag))
            return;

        _viewModel.ProjectEditor.RenumberPrioritiesFromOrder();
    }

    void Swatch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement source || _viewModel.SelectedProjectEdit is not ProjectEdit row)
            return;

        var wrap = new ItemsWrapGrid { Orientation = Orientation.Horizontal, MaximumRowsOrColumns = 4, Width = 188 };
        foreach (var hex in ColorUtil.Palette)
        {
            var color = hex;
            var button = new Button
            {
                Width = 26,
                Height = 26,
                Margin = new Thickness(3),
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0),
                Content = new Ellipse
                {
                    Width = 16,
                    Height = 16,
                    Fill = ColorUtil.ToBrush(color)
                }
            };
            button.Click += (_, _) =>
            {
                row.Color = color;
                _swatchFlyout?.Hide();
            };
            wrap.Children.Add(button);
        }

        _swatchFlyout = new Flyout { Content = wrap };
        _swatchFlyout.ShowAt(source);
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

    void LogItem_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Border border)
            border.Background = HoverBrush();
    }

    void LogItem_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Border border)
            border.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
    }

    static Brush HoverBrush()
        => Application.Current.Resources["SubtleFillColorSecondaryBrush"] as Brush
           ?? new SolidColorBrush(Microsoft.UI.Colors.Transparent);

    void HistoryLogTabs_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        var tag = (sender.SelectedItem as SelectorBarItem)?.Tag as string;
        _viewModel.ShowStopHistory = tag == "stops";
        _viewModel.ShowNotLoggedHistory = tag == "notlogged";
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

    const string TaskDragPrefix = "timetracker-task:";

    void TaskGrip_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not UIElement element)
            return;
        if (!e.GetCurrentPoint(element).Properties.IsLeftButtonPressed)
            return;

        e.Handled = true;
        _ = element.StartDragAsync(e.GetCurrentPoint(element));
    }

    void Task_DragStarting(UIElement sender, DragStartingEventArgs args)
    {
        if (sender is not FrameworkElement { DataContext: TaskEdit task })
        {
            args.Cancel = true;
            return;
        }

        args.Data.SetText(TaskDragPrefix + task.Id);
        args.AllowedOperations = DataPackageOperation.Move;
    }

    void TaskProjectList_DragOver(object sender, DragEventArgs e)
    {
        _ = sender;
        var project = ProjectFrom(e.OriginalSource as DependencyObject);
        if (project is not null && project.Id != _viewModel.SelectedTaskProject?.Id && e.DataView.Contains(StandardDataFormats.Text))
            e.AcceptedOperation = DataPackageOperation.Move;
        else
            e.AcceptedOperation = DataPackageOperation.None;
        e.Handled = true;
    }

    async void TaskProjectList_Drop(object sender, DragEventArgs e)
    {
        _ = sender;
        if (ProjectFrom(e.OriginalSource as DependencyObject) is not Project project)
            return;
        if (!e.DataView.Contains(StandardDataFormats.Text))
            return;

        var text = await e.DataView.GetTextAsync();
        if (string.IsNullOrEmpty(text) || !text.StartsWith(TaskDragPrefix, StringComparison.Ordinal))
            return;

        _viewModel.MoveTask(text[TaskDragPrefix.Length..], project.Id);
    }

    void TaskStar_Click(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleButton { DataContext: TaskEdit task } button)
            _viewModel.CommitTaskStar(task.Id, button.IsChecked == true);
    }

    void TaskComplete_Click(object sender, RoutedEventArgs e)
    {
        if (sender is CheckBox { DataContext: TaskEdit task } box)
            _viewModel.CommitTaskCompleted(task.Id, box.IsChecked == true);
    }

    void TaskTitle_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || sender is not TextBox { DataContext: TaskEdit task } box)
            return;

        e.Handled = true;
        box.Text = _viewModel.CommitTaskTitle(task.Id, box.Text);
    }

    void TaskTitle_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox { DataContext: TaskEdit task } box)
            box.Text = _viewModel.CommitTaskTitle(task.Id, box.Text);
    }

    void NewTask_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || sender is not TextBox box)
            return;

        e.Handled = true;
        AddTaskFromBox(box);
    }

    void NewTask_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox box)
            AddTaskFromBox(box);
    }

    void AddTaskFromBox(TextBox box)
    {
        var text = box.Text;
        if (string.IsNullOrWhiteSpace(text))
            return;

        box.Text = "";
        _viewModel.TryAddTask(text);
    }

    static Project? ProjectFrom(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is FrameworkElement { DataContext: TaskNavItem { IsAll: false, Project: Project project } })
                return project;
            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }
}