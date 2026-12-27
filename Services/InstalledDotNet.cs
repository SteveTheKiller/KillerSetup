using System.IO;
using System.Security;
using Microsoft.Win32;

namespace KillerSetup.Services;

/// <summary>The .NET Desktop Runtimes in the registry, where Microsoft's installer lists them. It is the 32-bit part of
/// the registry for every kind of .NET.</summary>
internal static class InstalledDotNet
{
    internal static IReadOnlyList<string> DesktopVersions()
    {
        try
        {
            using var hive = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            using var list = hive.OpenSubKey(@"SOFTWARE\dotnet\Setup\InstalledVersions\x64\sharedfx\Microsoft.WindowsDesktop.App");
            return list?.GetValueNames() ?? [];
        }
        catch (Exception error) when (error is IOException or SecurityException or UnauthorizedAccessException) { return []; }
    }
}
