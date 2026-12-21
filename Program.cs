using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using TimeTracker.Services;

namespace TimeTracker;

public static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        var cli = args is { Length: > 0 } ? args : Environment.GetCommandLineArgs().Skip(1).ToArray();
        if (!LaunchArguments.TryParse(cli, out var folder, out var error))
        {
            NativeMessage.Show(error ?? "The start arguments are not valid.");
            return;
        }

        LaunchArguments.Apply(folder);
        var instanceKey = LaunchArguments.IsFolderOverride ? "folder" : null;
        if (!SingleInstance.Claim(instanceKey))
        {
            SingleInstance.ActivateExisting();
            return;
        }

        Application.Start(p =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            new App();
        });
    }
}
