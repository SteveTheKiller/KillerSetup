namespace KillerSetup.Packages;

/// <summary>Asks the package manager which version of an app is installed. It only reads.</summary>
/// <param name="ask">Runs a program and gives its output, or null when it is missing or fails.</param>
public sealed class InstalledPackages(PackageKind kind, Func<string, string[], string?> ask)
{
    /// <param name="everyone">A package is always there for every account.</param>
    public string? Version(string app, bool everyone)
    {
        if (!everyone) return null;
        string package = app.ToLowerInvariant();
        return kind switch
        {
            // A removed package can still be listed, for the settings it left behind.
            PackageKind.Deb => ask("dpkg-query", ["-W", "-f", "${db:Status-Status} ${Version}", package])?.Trim().Split(' ') is ["installed", var version]
                ? Plain(version) : null,
            PackageKind.Rpm => ask("rpm", ["-q", "--qf", "%{VERSION}", package]) is { } answer ? Plain(answer.Trim()) : null,
            _ => null,
        };
    }

    /// <summary>The app's own version, without the package's revision after it.</summary>
    private static string? Plain(string version) => System.Version.TryParse(version.Split('-')[0], out var plain) ? plain.ToString() : null;
}
