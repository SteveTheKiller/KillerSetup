using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace KillerSetup.Shell;

public partial class MainWindow
{
    /// <summary>The part of the window's screen that the taskbar leaves free, in the window's own units.</summary>
    private Size WorkArea()
    {
        var fallback = new Size(SystemParameters.WorkArea.Width, SystemParameters.WorkArea.Height);
        // Before it is shown, a centered window goes to the screen with the pointer on it.
        IntPtr screen = !IsLoaded && WindowStartupLocation == WindowStartupLocation.CenterScreen && GetCursorPos(out POINT pointer)
            ? MonitorFromPoint(pointer, MONITOR_DEFAULTTONEAREST)
            : MonitorFromWindow(new WindowInteropHelper(this).Handle, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (screen == IntPtr.Zero || !GetMonitorInfo(screen, ref info)) return fallback;
        if (GetDpiForMonitor(screen, 0, out uint dpi, out _) != 0 || dpi == 0) return fallback;
        return new Size((info.rcWork.right - info.rcWork.left) * 96.0 / dpi, (info.rcWork.bottom - info.rcWork.top) * 96.0 / dpi);
    }

    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr screen, int kind, out uint x, out uint y);
}
