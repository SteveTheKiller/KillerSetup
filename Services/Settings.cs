using System.IO;
using System.Text.Json;

namespace KillerSetup.Services;

/// <summary>
/// The app's few settings (theme, accent, language, window size) as one JSON file in %APPDATA%\KillerSetup.
/// Every write goes through a temporary copy, so a crash mid-save leaves the previous settings.
/// </summary>
internal static class Settings
{
    private static string _filePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KillerSetup", "settings.json");
    private static Dictionary<string, string>? _values;

    /// <summary>Reads and writes another file, so a check never touches the user's own settings.</summary>
    internal static void UseFile(string path)
    {
        _filePath = path;
        _values = null;
    }

    internal static string? Get(string key) => Load().TryGetValue(key, out var value) ? value : null;

    internal static void Set(string key, string value)
    {
        var values = Load();
        if (values.TryGetValue(key, out var old) && old == value) return;
        values[key] = value;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            string temp = _filePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(values));
            if (File.Exists(_filePath)) File.Replace(temp, _filePath, null);
            else File.Move(temp, _filePath);
        }
        // A read-only or full disk loses the choice for next time, never the running window.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private static Dictionary<string, string> Load()
    {
        if (_values is not null) return _values;
        try
        {
            if (File.Exists(_filePath))
                _values = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_filePath));
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
        return _values ??= [];
    }
}
