using System.IO;
using System.Security;
using System.Text;
using KillerSetup.Features.Install;
using Microsoft.Win32;

namespace KillerSetup.Services;

/// <summary>What an app keeps in the account's registry, read before a copy of it is uninstalled. It is also in a .reg
/// file until all of it is known to be back, so nothing is lost when this program or the computer stops halfway.</summary>
internal sealed class SavedSettings : ISavedSettings
{
    /// <summary>What an installed copy writes about itself. It goes with that copy.</summary>
    private static readonly string[] Marks = ["Installed", "InstallPath", "Version", "RecoveryImagePath"];

    private sealed record Setting(string Key, string Name, object Data, RegistryValueKind Kind);

    private readonly List<string> _keys = [];
    private readonly List<Setting> _settings = [];
    private readonly string _file;

    private SavedSettings(string path, string file)
    {
        _file = file;
        using var key = Registry.CurrentUser.OpenSubKey(path);
        if (key is null) return;
        Read(key, path, top: true);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        using var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        byte[] text = [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(AsRegFile())];
        stream.Write(text, 0, text.Length);
        stream.Flush(flushToDisk: true);
    }

    internal static SavedSettings Save(string path, string folder, string app) =>
        new(path, Path.Combine(folder, $"{app} {DateTime.Now:yyyy-MM-dd HH-mm-ss} {Guid.NewGuid().ToString("N").Substring(0, 4)}.reg"));

    private void Read(RegistryKey key, string path, bool top)
    {
        _keys.Add(path);
        foreach (string name in key.GetValueNames())
            if (!(top && Marks.Contains(name, StringComparer.OrdinalIgnoreCase)))
                _settings.Add(new(path, name, key.GetValue(name, "", RegistryValueOptions.DoNotExpandEnvironmentNames), key.GetValueKind(name)));
        foreach (string name in key.GetSubKeyNames())
        {
            using var sub = key.OpenSubKey(name) ?? throw new IOException("A settings key is gone.");
            Read(sub, path + "\\" + name, top: false);
        }
    }

    public string? PutBack(bool keepFile = false)
    {
        if (_keys.Count == 0) return null;
        try
        {
            foreach (string path in _keys)
                using (var key = Registry.CurrentUser.CreateSubKey(path) ?? throw new IOException("A settings key could not be made."))
                    foreach (var setting in _settings.Where(setting => setting.Key == path && !IsThere(key, setting)))
                        key.SetValue(setting.Name, setting.Data, setting.Kind);
            foreach (string path in _keys)
                using (var key = Registry.CurrentUser.OpenSubKey(path))
                    if (key is null || !_settings.Where(setting => setting.Key == path).All(setting => IsThere(key, setting))) return _file;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException or ArgumentException) { return _file; }
        if (keepFile) return null;
        try { File.Delete(_file); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }   // one file too many, and nothing lost
        return null;
    }

    private static bool IsThere(RegistryKey key, Setting setting) =>
        key.GetValue(setting.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is { } data
        && key.GetValueKind(setting.Name) == setting.Kind && Bytes(data).SequenceEqual(Bytes(setting.Data));

    private string AsRegFile()
    {
        var text = new StringBuilder("Windows Registry Editor Version 5.00\r\n");
        foreach (string path in _keys)
        {
            text.Append("\r\n[HKEY_CURRENT_USER\\").Append(path).Append("]\r\n");
            foreach (var setting in _settings.Where(setting => setting.Key == path))
                text.Append(setting.Name.Length == 0 ? "@" : "\"" + setting.Name.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"")
                    .Append("=hex(").Append(Math.Max(0, (int)setting.Kind).ToString("x")).Append("):")
                    .Append(BitConverter.ToString(Bytes(setting.Data)).Replace('-', ',').ToLowerInvariant()).Append("\r\n");
        }
        return text.ToString();
    }

    /// <summary>The value as Windows stores it.</summary>
    private static byte[] Bytes(object data) => data switch
    {
        string text => Encoding.Unicode.GetBytes(text + "\0"),
        string[] texts => Encoding.Unicode.GetBytes(string.Concat(texts.Select(text => text + "\0")) + "\0"),
        int number => BitConverter.GetBytes(number),
        long number => BitConverter.GetBytes(number),
        byte[] bytes => bytes,
        _ => throw new IOException("A setting is of an unknown kind."),
    };
}
