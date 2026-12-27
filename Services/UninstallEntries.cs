using System.IO;
using System.Security;
using Microsoft.Win32;

namespace KillerSetup.Services;

/// <summary>Reads the version an app left in Windows' list of installed apps. It never writes there.</summary>
internal static class UninstallEntries
{
    internal static string? DisplayVersion(string app, bool allUsers)
    {
        try
        {
            using var hive = RegistryKey.OpenBaseKey(allUsers ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, RegistryView.Registry64);
            using var entry = hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + app);
            return entry?.GetValue("DisplayVersion") as string;
        }
        catch (Exception error) when (error is IOException or SecurityException or UnauthorizedAccessException) { return null; }
    }
}
