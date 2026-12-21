using System.Runtime.InteropServices;

namespace TimeTracker.Services;

static class NativeMessage
{
    public static void Show(string text)
    {
        MessageBoxW(IntPtr.Zero, text, "Focus", 0x00000010);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);
}
