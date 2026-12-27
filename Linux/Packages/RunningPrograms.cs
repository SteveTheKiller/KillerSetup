namespace KillerSetup.Packages;

/// <summary>Which running programs belong to an installed app.</summary>
public static class RunningPrograms
{
    /// <param name="ourImage">The app's AppImage in the Applications folder.</param>
    /// <param name="program">The file the program runs from. The system adds a word to it once an update replaced the file.</param>
    /// <param name="image">The program's APPIMAGE, which everything an AppImage starts gets too.</param>
    /// <param name="mount">Its APPDIR. Only the app itself runs from in there.</param>
    public static bool IsOf(string app, string ourImage, string? program, string? image, string? mount) => program is not null
        && (program.StartsWith($"/opt/{app}/", StringComparison.Ordinal)
            || program.StartsWith($"/usr/lib/{app.ToLowerInvariant()}/", StringComparison.Ordinal)
            || image == ourImage && mount is { Length: > 1 } && program.StartsWith(mount.TrimEnd('/') + "/", StringComparison.Ordinal));

    /// <summary>The process ids. Another account's programs can't be looked into and are left out.</summary>
    public static IReadOnlyCollection<int> Of(string app, string ourImage)
    {
        var found = new List<int>();
        foreach (string folder in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(folder), out int id)) continue;
            try
            {
                string? program = new FileInfo(folder + "/exe").LinkTarget;
                if (program is null) continue;
                var set = File.ReadAllText(folder + "/environ").Split('\0');
                string? Value(string name) => set.FirstOrDefault(line => line.StartsWith(name + "=", StringComparison.Ordinal))?[(name.Length + 1)..];
                if (IsOf(app, ourImage, program, Value("APPIMAGE"), Value("APPDIR"))) found.Add(id);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }   // it ended, or isn't ours
        }
        return found;
    }
}
