using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using TimeTracker.Models;
using TimeTracker.Views;

namespace TimeTracker.Services;

public static class DialogService
{
    const string ReasonItemTemplateXaml =
        """
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
          <Grid ColumnSpacing="8">
            <Grid.ColumnDefinitions>
              <ColumnDefinition Width="Auto"/>
              <ColumnDefinition Width="*"/>
              <ColumnDefinition Width="Auto"/>
            </Grid.ColumnDefinitions>
            <Ellipse Width="12" Height="12" Fill="{Binding Swatch}" Visibility="{Binding SwatchVisibility}" VerticalAlignment="Center"/>
            <TextBlock Grid.Column="1" Text="{Binding Label}" VerticalAlignment="Center"/>
            <Button Grid.Column="2" Command="{Binding DeleteCommand}"
                    Visibility="{Binding DeleteVisibility}"
                    Background="Transparent" BorderThickness="0" Padding="6,4"
                    MinWidth="32" MinHeight="32" AllowFocusOnInteraction="True"
                    ToolTipService.ToolTip="Remove from list"
                    AutomationProperties.Name="Remove from list">
              <FontIcon FontFamily="Segoe MDL2 Assets" Glyph="&#xE74D;" FontSize="12"/>
            </Button>
          </Grid>
        </DataTemplate>
        """;

    public static async Task<StopReasonChoice?> AskReasonAsync(
        XamlRoot xamlRoot,
        bool endingSession,
        DateTimeOffset stoppedAt,
        long stoppedSeconds,
        IReadOnlyList<string>? savedReasons = null,
        IReadOnlyList<Project>? projects = null,
        bool startNewSession = false,
        Action<string>? forgetReason = null,
        DateTimeOffset? continueAt = null,
        string? initialReason = null,
        Project? initialProject = null,
        bool keepPaused = false)
    {
        var items = new ObservableCollection<ReasonListItem>();
        var boxes = new List<ComboBox>();
        foreach (var project in projects ?? [])
            items.Add(ReasonListItem.FromProject(project));
        foreach (var reason in savedReasons ?? [])
        {
            ReasonListItem? item = null;
            item = ReasonListItem.FromText(reason, forgetReason is null ? null : () =>
            {
                forgetReason(reason);
                items.Remove(item!);
                foreach (var combo in boxes)
                {
                    if (ReferenceEquals(combo.SelectedItem, item))
                        combo.SelectedItem = null;
                }
            });
            items.Add(item);
        }

        var template = (DataTemplate)XamlReader.Load(ReasonItemTemplateXaml);
        var comboStyle = ComboItemStretchStyle();
        var rows = new List<ReasonRow>();
        var primaryHost = new Grid();
        var rowsPanel = new StackPanel { Spacing = 8 };
        ComboBox? primaryCombo = null;
        ScrollViewer tableHost = null!;
        var hint = new TextBlock
        {
            Text = StopReasonTimeline.ReasonRequired,
            Foreground = (Brush)Application.Current.Resources["SystemFillColorCriticalBrush"],
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Margin = new Thickness(0, 8, 0, 0),
            TextWrapping = TextWrapping.Wrap
        };
        var note = new TextBlock
        {
            Text = "The first reason keeps the time that is left.",
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Opacity = 0.85,
            Margin = new Thickness(0, 8, 0, 0),
            TextWrapping = TextWrapping.Wrap,
            Visibility = Visibility.Collapsed
        };
        StopReasonChoice? ready = null;

        ComboBox CreateBox()
        {
            var combo = new ComboBox
            {
                IsEditable = true,
                PlaceholderText = "Reason",
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                MinWidth = 240,
                ItemTemplate = template,
                ItemsSource = items,
                ItemContainerStyle = comboStyle
            };
            combo.SelectionChanged += (_, _) => UpdateHint();
            combo.Loaded += (_, _) =>
            {
                if (FindDescendant<TextBox>(combo) is { } inner)
                    inner.TextChanged += (_, _) => UpdateHint();
            };
            boxes.Add(combo);
            return combo;
        }

        ReasonRow CreateRow(bool withTime)
        {
            var combo = CreateBox();
            var grid = new Grid { ColumnSpacing = 8 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.Children.Add(combo);

            TextBox? time = null;
            if (withTime)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                time = new TextBox
                {
                    PlaceholderText = "Time",
                    Width = 96,
                    VerticalAlignment = VerticalAlignment.Center
                };
                ToolTipService.SetToolTip(time, "Minutes, or a start time like 17:18");
                time.TextChanged += (_, _) => UpdateHint();
                Grid.SetColumn(time, 1);
                grid.Children.Add(time);
            }

            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var remove = new Button
            {
                Width = 32,
                Height = 32,
                Padding = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
                Content = new FontIcon
                {
                    FontFamily = new FontFamily("Segoe MDL2 Assets"),
                    Glyph = "\uE711",
                    FontSize = 12
                }
            };
            AutomationProperties.SetName(remove, "Remove reason");
            ToolTipService.SetToolTip(remove, "Remove reason");
            Grid.SetColumn(remove, withTime ? 2 : 1);
            grid.Children.Add(remove);
            var row = new ReasonRow(combo, time, grid);
            remove.Click += (_, _) => RemoveRow(row);
            return row;
        }

        void ShowTable(bool show)
        {
            primaryHost.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
            tableHost.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            note.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        }

        void ClearTable()
        {
            foreach (var row in rows)
                boxes.Remove(row.Reason);
            rows.Clear();
            rowsPanel.Children.Clear();
        }

        void RemoveRow(ReasonRow row)
        {
            rows.Remove(row);
            boxes.Remove(row.Reason);
            rowsPanel.Children.Remove(row.Root);
            if (rows.Count == 1)
            {
                ApplyReason(primaryCombo!, rows[0].Reason);
                ClearTable();
                ShowTable(false);
            }
            else if (rows.Count == 0)
            {
                ApplyReason(primaryCombo!, row.Reason);
                ShowTable(false);
            }

            UpdateHint();
        }

        void AddReason()
        {
            if (rows.Count == 0)
            {
                var first = CreateRow(withTime: false);
                rows.Add(first);
                rowsPanel.Children.Add(first.Root);
                ApplyReason(first.Reason, primaryCombo!);
            }

            var added = CreateRow(withTime: true);
            rows.Add(added);
            rowsPanel.Children.Add(added.Root);
            ShowTable(true);
            UpdateHint();
            added.Reason.Focus(FocusState.Programmatic);
        }

        StopReasonChoice? Build(DateTimeOffset continueAt)
        {
            var editors = rows.Count > 0
                ? rows
                : new List<ReasonRow> { new(primaryCombo!, null, primaryHost) };
            var drafts = new List<StopReasonDraft>(editors.Count);
            foreach (var row in editors)
            {
                var (text, project) = ReadReason(row.Reason);
                drafts.Add(new StopReasonDraft
                {
                    Text = text,
                    Project = project,
                    TimeText = row.Time?.Text
                });
            }

            if (!StopReasonTimeline.TryBuild(stoppedAt, continueAt, drafts, out var built, out var error))
            {
                hint.Text = error;
                hint.Visibility = Visibility.Visible;
                return null;
            }

            hint.Visibility = Visibility.Collapsed;
            return StopReasonChoice.ForParts(built);
        }

        void UpdateHint()
        {
            if (primaryCombo is null)
                return;
            ready = Build(continueAt ?? DateTimeOffset.Now);
        }

        primaryCombo = CreateBox();
        primaryHost.Children.Add(primaryCombo);
        var seededProject = initialProject is null
            ? null
            : items.FirstOrDefault(item => item.Project?.Id == initialProject.Id);
        if (seededProject is not null || !string.IsNullOrWhiteSpace(initialReason))
        {
            var text = seededProject?.Label ?? initialReason!.Trim();
            void WriteReason()
            {
                if (seededProject is not null)
                    primaryCombo.SelectedItem = seededProject;
                primaryCombo.Text = text;
            }

            if (primaryCombo.IsLoaded)
                WriteReason();
            else
                primaryCombo.Loaded += (_, _) => WriteReason();
        }

        var clock = stoppedAt.ToLocalTime().ToString("HH:mm:ss", CultureInfo.CurrentCulture);
        var duration = TimeMath.FormatShort(stoppedSeconds);
        var times = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 8, 0, 20)
        };
        times.Children.Add(new TextBlock
        {
            Text = duration,
            FontSize = 48,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center
        });
        times.Children.Add(new TextBlock
        {
            Text = "Stopped at " + clock,
            FontSize = 13,
            Opacity = 0.65,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 6, 0, 0)
        });
        if (continueAt is DateTimeOffset endedAt)
        {
            times.Children.Add(new TextBlock
            {
                Text = "Until " + endedAt.ToLocalTime().ToString("HH:mm:ss", CultureInfo.CurrentCulture),
                FontSize = 13,
                Opacity = 0.65,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0)
            });
        }

        var add = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            Width = 36,
            Height = 36,
            Margin = new Thickness(0, 8, 0, 0),
            Padding = new Thickness(0),
            Content = new FontIcon
            {
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                Glyph = "\uE710",
                FontSize = 14
            }
        };
        AutomationProperties.SetName(add, "Add reason");
        ToolTipService.SetToolTip(add, "Add reason");
        add.Click += (_, _) => AddReason();

        tableHost = new ScrollViewer
        {
            Content = rowsPanel,
            MaxHeight = 280,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Visibility = Visibility.Collapsed
        };
        var content = new StackPanel { MinWidth = 420 };
        content.Children.Add(times);
        content.Children.Add(primaryHost);
        content.Children.Add(tableHost);
        content.Children.Add(add);
        content.Children.Add(note);
        content.Children.Add(hint);

        var dialog = new ContentDialog
        {
            Title = "Why did you stop?",
            Content = content,
            PrimaryButtonText = continueAt is not null
                ? "Apply"
                : keepPaused ? "Submit"
                : endingSession ? "End session" : startNewSession ? "Start new session" : "Resume",
            CloseButtonText = continueAt is not null ? "Cancel" : "Stay paused",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = xamlRoot
        };

        dialog.PrimaryButtonClick += (_, args) =>
        {
            ready = Build(continueAt ?? DateTimeOffset.Now);
            if (ready is null)
                args.Cancel = true;
        };

        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary ? ready : null;
    }

    static void ApplyReason(ComboBox target, ComboBox source)
    {
        var text = source.Text ?? "";
        var selected = source.SelectedItem is ReasonListItem item
            && string.Equals(text.Trim(), item.Label, StringComparison.OrdinalIgnoreCase)
            ? source.SelectedItem
            : null;

        void Write()
        {
            target.SelectedItem = selected;
            target.Text = text;
        }

        if (target.IsLoaded)
        {
            Write();
            return;
        }

        void OnLoaded(object sender, RoutedEventArgs e)
        {
            target.Loaded -= OnLoaded;
            Write();
        }

        target.Loaded += OnLoaded;
    }

    static (string Text, Project? Project) ReadReason(ComboBox box)
    {
        var typed = box.Text?.Trim() ?? "";
        if (box.SelectedItem is ReasonListItem { Project: { } project }
            && (typed.Length == 0 || string.Equals(typed, project.Name, StringComparison.OrdinalIgnoreCase)))
            return (project.Name, project);
        return (typed, null);
    }

    sealed class ReasonRow(ComboBox reason, TextBox? time, Grid root)
    {
        public ComboBox Reason { get; } = reason;
        public TextBox? Time { get; } = time;
        public Grid Root { get; } = root;
    }

    sealed class ReasonListItem
    {
        public string Label { get; init; } = "";
        public Project? Project { get; init; }
        public Brush Swatch { get; init; } = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        public Visibility SwatchVisibility { get; init; } = Visibility.Collapsed;
        public ICommand? DeleteCommand { get; init; }
        public Visibility DeleteVisibility { get; init; } = Visibility.Collapsed;

        public override string ToString() => Label;

        public static ReasonListItem FromProject(Project project)
            => new()
            {
                Label = project.Name,
                Project = project,
                Swatch = ColorUtil.ToBrush(project.Color),
                SwatchVisibility = Visibility.Visible
            };

        public static ReasonListItem FromText(string reason, Action? onDelete = null)
            => new()
            {
                Label = reason,
                DeleteCommand = onDelete is null ? null : new ActionCommand(onDelete),
                DeleteVisibility = onDelete is null ? Visibility.Collapsed : Visibility.Visible
            };
    }

    sealed class ActionCommand(Action execute) : ICommand
    {
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => execute();
        public event EventHandler? CanExecuteChanged { add { } remove { } }
    }

    static Style ComboItemStretchStyle()
    {
        var style = new Style(typeof(ComboBoxItem))
        {
            BasedOn = Application.Current.Resources["DefaultComboBoxItemStyle"] as Style
        };
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
        return style;
    }

    static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match)
                return match;
            if (FindDescendant<T>(child) is { } nested)
                return nested;
        }

        return null;
    }

    public static async Task<LifeCalendarProfile?> AskDateOfBirthAsync(
        XamlRoot xamlRoot,
        DateOnly? current,
        int expectedYears)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var start = current ?? today.AddYears(-30);
        if (start > today)
            start = today;
        if (start.Year < 1900)
            start = new DateOnly(1900, 1, 1);

        var picker = new DatePicker
        {
            Header = "Date of birth",
            MinYear = new DateTimeOffset(new DateTime(1900, 1, 1)),
            Date = new DateTimeOffset(start.ToDateTime(TimeOnly.MinValue)),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        picker.MaxYear = new DateTimeOffset(today.ToDateTime(new TimeOnly(23, 59, 59)));

        var years = new NumberBox
        {
            Header = "Expected years",
            Value = LifeCalendar.ClampExpectedYears(expectedYears),
            Minimum = LifeCalendar.MinExpectedYears,
            Maximum = LifeCalendar.MaxExpectedYears,
            SmallChange = 1,
            LargeChange = 5,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            Width = 160,
            HorizontalAlignment = HorizontalAlignment.Left
        };

        var fields = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 16,
            Children = { picker, years }
        };

        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(new TextBlock
        {
            Text = "Saved with your settings and used only to draw your life calendar. Expected years is how long the grid runs, from 1 to 150. 120 is the default.",
            TextWrapping = TextWrapping.Wrap
        });
        content.Children.Add(fields);

        var dialog = new ContentDialog
        {
            Title = "Life calendar",
            Content = content,
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = xamlRoot
        };

        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary)
            return null;

        var picked = DateOnly.FromDateTime(picker.Date.Date);
        if (picked > today)
            return null;

        var expectancy = double.IsFinite(years.Value)
            ? LifeCalendar.ClampExpectedYears((int)Math.Round(years.Value))
            : LifeCalendar.DefaultExpectedYears;
        return new LifeCalendarProfile(picked, expectancy);
    }

    public static async Task<ProjectChangeChoice?> AskProjectChangeAsync(XamlRoot xamlRoot, string projectName)
    {
        var dialog = new ContentDialog
        {
            Title = "Change project",
            Content = new TextBlock
            {
                Text = $"Bring this session's elapsed time to {projectName}, or start {projectName} from zero? Time already saved stays on the project that earned it when you start over.",
                TextWrapping = TextWrapping.Wrap
            },
            PrimaryButtonText = "Bring elapsed time",
            SecondaryButtonText = "Start from zero",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = xamlRoot
        };

        var result = await dialog.ShowAsync();
        return result switch
        {
            ContentDialogResult.Primary => ProjectChangeChoice.MoveElapsed,
            ContentDialogResult.Secondary => ProjectChangeChoice.StartFromZero,
            _ => null
        };
    }

    public static async Task ShowErrorAsync(XamlRoot? xamlRoot, string message)
    {
        if (xamlRoot is null)
            return;

        var dialog = new ContentDialog
        {
            Title = "Focus",
            Content = message,
            CloseButtonText = "OK",
            XamlRoot = xamlRoot
        };
        await dialog.ShowAsync();
    }
}