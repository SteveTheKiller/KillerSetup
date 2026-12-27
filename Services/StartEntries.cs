using System.IO;
using System.Security;
using Microsoft.Win32;

namespace KillerSetup.Services;

/// <summary>What starts an app with Windows for this account, read before one of its two copies is removed. The released
/// uninstallers delete it whichever copy it starts. Afterwards it is back, and starts the copy that stayed.</summary>
internal sealed class StartEntries
{
    internal const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private readonly string _key;
    private readonly string? _account, _everyone;
    private readonly Dictionary<string, string> _commands = [];

    /// <param name="account">The folder of the copy that goes, and everyone the folder of the one that stays.</param>
    /// <param name="key">Another key in tests.</param>
    internal StartEntries(string? account, string? everyone, string key = RunKey)
    {
        (_account, _everyone, _key) = (account, everyone, key);
        using var run = Registry.CurrentUser.OpenSubKey(key);
        foreach (string name in run?.GetValueNames() ?? [])
            if (run!.GetValue(name) is string command && (Inside(command, account) ?? Inside(command, everyone)) is not null) _commands[name] = command;
    }

    /// <summary>It never throws: the app is there all the same, and its own option turns this on again.</summary>
    internal void PutBack(bool accountCopyIsGone)
    {
        try
        {
            using var run = Registry.CurrentUser.CreateSubKey(_key);
            foreach (var entry in _commands)
                if (Wanted(entry.Value, run.GetValue(entry.Key) as string, _account, _everyone, accountCopyIsGone) is { } command) run.SetValue(entry.Key, command);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException) { }
    }

    /// <summary>The command to write, or null to leave what is there.</summary>
    internal static string? Wanted(string before, string? now, string? account, string? everyone, bool accountCopyIsGone)
    {
        string wanted = accountCopyIsGone && Inside(before, account) is { } rest && everyone is not null ? "\"" + everyone.TrimEnd('\\') + "\\" + rest : before;
        // One that starts something else by now was changed by someone, and is theirs.
        bool lost = now is null || accountCopyIsGone && Inside(now, account) is not null;
        return lost && wanted != now ? wanted : null;
    }

    /// <summary>What follows the folder in a command that starts a program in it, such as KillerShot.exe" --minimized.</summary>
    private static string? Inside(string command, string? folder) =>
        folder is not null && UninstallEntries.Split(command) is { } parts && parts.Program.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)
            ? command.Substring(folder.TrimEnd('\\').Length + 2) : null;
}
