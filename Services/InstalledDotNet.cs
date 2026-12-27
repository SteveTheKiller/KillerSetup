using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace KillerSetup.Services;

/// <summary>The .NET Desktop Runtimes on this computer, found in the folder where the apps' own installers look, so both
/// give the same answer.</summary>
internal static class InstalledDotNet
{
    internal static IReadOnlyList<string> DesktopVersions()
    {
        string dotnet = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet");
        // The apps are x64. On Arm64 Windows the folder itself holds the Arm64 runtime, which they can't use.
        if (IsArm64()) dotnet = Path.Combine(dotnet, "x64");
        string runtimes = Path.Combine(dotnet, "shared", "Microsoft.WindowsDesktop.App");
        try { return Directory.Exists(runtimes) ? [.. Directory.GetDirectories(runtimes).Select(Path.GetFileName)] : []; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return []; }
    }

    private static bool IsArm64()
    {
        const ushort arm64 = 0xAA64;
        try
        {
            using var self = Process.GetCurrentProcess();
            return IsWow64Process2(self.Handle, out _, out ushort native) && native == arm64;
        }
        catch (EntryPointNotFoundException) { return false; }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWow64Process2(IntPtr process, out ushort processMachine, out ushort nativeMachine);
}
