using Microsoft.UI.Xaml;
using TimeTracker.Models;
using TimeTracker.Services;
using TimeTracker.ViewModels;
using TimeTracker.Views;

namespace TimeTracker;

public partial class App : Application
{
    Window? _window;
    public static MainWindow? Main { get; private set; }

    public App()
    {
        SessionNotifier.Register();
        InitializeComponent();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        UnhandledException += OnUnhandled;

        var store = new TimeStore();
        if (LaunchArguments.IsFolderOverride)
        {
            store.RememberDataFolder = false;
            try
            {
                store.UseFolder(LaunchArguments.DataFolder!, TrackerSettings.CreateDefault(), rememberPath: false);
            }
            catch (Exception ex)
            {
                NativeMessage.Show(ex.Message);
                Exit();
                return;
            }
        }
        else if (!store.TryLoadExistingFolder())
        {
            var setup = new SettingsWindow(store, firstRun: true, activeProjectId: null);
            SingleInstance.Bind(setup);
            if (!await setup.ShowModalAsync())
            {
                Exit();
                return;
            }
        }

        var viewModel = new MainViewModel(store, new SessionClock(store), new AlarmPlayer());
        _window = new MainWindow(viewModel);
        Main = (MainWindow)_window;
        SingleInstance.Bind(_window);
        _window.Activate();
    }

    async void OnUnhandled(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        var root = Main?.Content as FrameworkElement;
        await DialogService.ShowErrorAsync(root?.XamlRoot, e.Exception.Message);
    }
}