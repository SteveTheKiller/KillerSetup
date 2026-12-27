using KillerFamily.Deployment;
using KillerSetup.Services;

namespace KillerSetup;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Comes before the window, the settings and the theme: this copy has administrator rights and uses nothing of the user's.
        if (args.Length == 2 && args[0] == ElevatedCopy.Argument) return ElevatedCopy.Run(args[1]);
        if (args.Length == 0 && RestartedWithNormalRights()) return 0;

        var app = new App();
        app.InitializeComponent();
        return app.Run();
    }

    /// <summary>Started as administrator, an installer would put everything there for everyone. So the window belongs to a
    /// copy with normal rights, and Windows asks when a run needs more. Where Windows has no such copy to give, this one
    /// goes on, and work for one account is left alone.</summary>
    private static bool RestartedWithNormalRights()
    {
        if (!InstallerExitCodes.IsElevated()) return false;
        try { DesktopLaunch.Start(UpdateComputer.OwnPath(), "").Dispose(); return true; }
        catch (Exception error) when (error is System.IO.IOException or System.ComponentModel.Win32Exception or ArgumentException) { return false; }
    }
}
