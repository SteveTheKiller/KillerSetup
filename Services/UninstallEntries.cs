using System.IO;
using System.Security;
using Microsoft.Win32;

namespace KillerSetup.Services;

/// <summary>Reads what an app left in Windows' list of installed apps. It never writes there.</summary>
internal static class UninstallEntries
{
    internal static string? DisplayVersion(string app, bool allUsers) => Read(app, allUsers, "DisplayVersion");

    /// <summary>The folder it is installed in.</summary>
    internal static string? Folder(string app, bool allUsers) => Read(app, allUsers, "InstallLocation") is { Length: > 3 } folder ? folder : null;

    /// <summary>The command that uninstalls it without a window.</summary>
    internal static (string Program, string Arguments)? QuietUninstall(string app, bool allUsers) => Split(Read(app, allUsers, "QuietUninstallString"));

    /// <summary>A command whose program is a whole path in quotes, as every Killer app writes it. For anything else Windows
    /// would go looking for the program, and could find a wrong one.</summary>
    internal static (string Program, string Arguments)? Split(string? command)
    {
        if (command is not ['"', ..] || command.IndexOf('"', 1) is not (> 4 and var end)) return null;
        string program = command.Substring(1, end - 1);
        return char.IsLetter(program[0]) && program.Substring(1, 2) == @":\" ? (program, command.Substring(end + 1).Trim()) : null;
    }

    private static string? Read(string app, bool allUsers, string value)
    {
        try
        {
            using var hive = RegistryKey.OpenBaseKey(allUsers ? RegistryHive.LocalMachine : RegistryHive.CurrentUser, RegistryView.Registry64);
            using var entry = hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + app);
            return entry?.GetValue(value) as string;
        }
        catch (Exception error) when (error is IOException or SecurityException or UnauthorizedAccessException) { return null; }
    }
}
