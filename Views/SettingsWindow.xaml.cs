using Microsoft.UI.Xaml;
using TimeTracker.Services;
using TimeTracker.ViewModels;
using WinRT.Interop;

namespace TimeTracker.Views;

public sealed partial class SettingsWindow : Window
{
    readonly SettingsViewModel _viewModel;
    readonly bool _firstRun;
    bool _saved;
    TaskCompletionSource<bool>? _modalTask;

    public SettingsWindow(TimeStore store, bool firstRun, string? activeProjectId)
    {
        InitializeComponent();
        WindowHelper.Configure(this, 760, 520, 560, 320);
        _firstRun = firstRun;
        _viewModel = new SettingsViewModel(store, firstRun, activeProjectId);
        Root.DataContext = _viewModel;
        if (firstRun)
            Title = "Choose where to save";

        Closed += (_, _) => _modalTask?.TrySetResult(_saved);
    }

    public Task<bool> ShowModalAsync()
    {
        _modalTask = new TaskCompletionSource<bool>();
        Activate();
        return _modalTask.Task;
    }

    void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.TrySave())
        {
            _saved = true;
            Close();
        }
    }

    void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (_firstRun)
        {
            _saved = false;
            Close();
            Application.Current.Exit();
            return;
        }

        _saved = false;
        Close();
    }

    async void Browse_Click(object sender, RoutedEventArgs e)
    {
        var owner = WindowNative.GetWindowHandle(this);
        var picked = await DataFolderPicker.PickAsync("Choose where Time Tracker saves history", _viewModel.DataFolder, owner);
        if (!string.IsNullOrWhiteSpace(picked))
            _viewModel.DataFolder = picked;
    }
}
