using System.Security.Cryptography;
using System.Text;

namespace KillerSetup.Packages;

/// <summary>The apps as AppImages in the user's own Applications folder, each with an entry in the menu. Copies anywhere else
/// are the user's and are left alone.</summary>
/// <param name="data">The user's data folder, where the desktop finds menu entries and icons.</param>
/// <param name="unpack">Gives the files at the top of an AppImage that fit a pattern, by their names. None when it can't.</param>
public sealed class AppImages(string home, string data, Func<string, string, IReadOnlyDictionary<string, byte[]>> unpack)
{
    private const string Head = "[Desktop Entry]\n";

    public string PathOf(string app) => Path.Combine(home, "Applications", app + ".AppImage");

    /// <summary>The version the AppImage says it has, or null when there is none.</summary>
    public string? Version(string app)
    {
        if (!File.Exists(PathOf(app))) return null;
        const string key = "X-AppImage-Version=";
        string? said = Entry(PathOf(app)).Text?.Split('\n').FirstOrDefault(line => line.StartsWith(key, StringComparison.Ordinal))?[key.Length..];
        return System.Version.TryParse(said, out var version) ? version.ToString() : null;
    }

    /// <summary>Puts a checked download in place. A copy that runs goes on undisturbed.</summary>
    public void Install(string app, string download)
    {
        string image = PathOf(app), part = Path.Combine(Path.GetDirectoryName(image)!, $".{app}.AppImage.part");
        Directory.CreateDirectory(Path.GetDirectoryName(image)!);
        try
        {
            // The download may be on another disk. The last step is one that happens whole or not at all.
            File.Move(download, part, overwrite: true);
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(part, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                    | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            File.Move(part, image, overwrite: true);
        }
        catch { File.Delete(part); throw; }
        try { AddToMenu(app, image); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { /* It is installed, and starts from its folder. */ }
    }

    private (string? Name, string? Text) Entry(string image) => unpack(image, "*.desktop").FirstOrDefault() is { Key: { } name, Value: { } text }
        ? (name, Encoding.UTF8.GetString(text).Replace("\r\n", "\n")) : (null, null);

    private void AddToMenu(string app, string image)
    {
        if (Entry(image) is not ({ } name, { } text)) return;
        string own = Path.Combine(data, "applications", name);
        if (File.Exists(own) && File.ReadAllText(own) is var written && !Wrote(written, "KillerSetup") && !Wrote(written, app)) return;

        // A name of its own, so it is never in the way of an icon that something else put there.
        string icon = "killersetup-" + app.ToLowerInvariant();
        if (unpack(image, "*.png").Values.FirstOrDefault() is { } picture)
        {
            string theme = Path.Combine(data, "icons", "hicolor"), pictures = Path.Combine(theme, "256x256", "apps");
            Directory.CreateDirectory(pictures);
            File.WriteAllBytes(Path.Combine(pictures, icon + ".png"), picture);
            // GNOME looks for new icons only when the theme's own folder has changed.
            Directory.SetLastWriteTimeUtc(theme, DateTime.UtcNow);
            text = Pointed(text, "Icon=", _ => icon, onlyFirst: true);
        }
        string start = Quoted(image);
        text = Pointed(text, "Exec=", command => start + command[command.Split(' ')[0].Length..], onlyFirst: false);
        // The entry disappears from the menu when the user deletes the AppImage.
        text = text.Replace(Head, $"{Head}TryExec={image.Replace("\\", "\\\\")}\n");
        text = text.Replace(Head, $"{Head}X-KillerSetup-Check={Sum(text)}\n");
        Directory.CreateDirectory(Path.GetDirectoryName(own)!);
        // Deleted first, because Plasma misses an entry that is written over.
        File.Delete(own);
        File.WriteAllText(own, text);
    }

    private static string Pointed(string entry, string key, Func<string, string> value, bool onlyFirst)
    {
        string[] lines = entry.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith(key, StringComparison.Ordinal)) continue;
            lines[i] = key + value(lines[i][key.Length..]);
            if (onlyFirst) break;
        }
        return string.Join('\n', lines);
    }

    /// <summary>A path as an entry's command line reads it: these four still mean something inside quotes, the file format reads
    /// each backslash twice, and % starts a field.</summary>
    private static string Quoted(string path) =>
        "\"" + string.Concat(path.Select(c => c is '\\' or '"' or '`' or '$' ? "\\" + c : c.ToString())).Replace("\\", "\\\\").Replace("%", "%%") + "\"";

    /// <summary>Whether the entry is still as that program wrote it. The apps and KillerSetup put the sum of the text in it.</summary>
    private static bool Wrote(string entry, string program) =>
        entry.Split('\n').FirstOrDefault(line => line.StartsWith($"X-{program}-Check=", StringComparison.Ordinal)) is { } check
        && check == $"X-{program}-Check=" + Sum(entry.Replace(check + "\n", ""));

    private static string Sum(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
}
