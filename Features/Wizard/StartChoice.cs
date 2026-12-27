using System.Text.RegularExpressions;
using KillerSetup.Features.Catalog;

namespace KillerSetup.Features.Wizard;

/// <summary>The apps that are ticked at the start, on Windows. A site offers this same program under a name of its own, such
/// as KillerSetup-KillerPDF.exe or KillerSetup-All.exe. The name decides the ticks and nothing else.</summary>
public static class StartChoice
{
    internal const string Switch = "--app";
    private const string Everything = "All";

    /// <param name="file">The path this program was started from.</param>
    /// <returns>One app, all of them, or none.</returns>
    public static IReadOnlyList<KillerApp> From(string file, IReadOnlyList<string> arguments)
    {
        int at = arguments.ToList().IndexOf(Switch);
        if (at >= 0) return at + 1 < arguments.Count ? Named(arguments[at + 1]) : [];

        string name = file.Substring(file.LastIndexOfAny(['\\', '/']) + 1);
        // A browser puts a number behind the name of a second download.
        var match = Regex.Match(name, @"^KillerSetup-([a-z]+)\s?(\(\d+\))?\.exe$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? Named(match.Groups[1].Value) : [];
    }

    /// <summary>The arguments that ask another copy for the same apps.</summary>
    internal static string Arguments(IReadOnlyList<KillerApp> wanted) =>
        wanted.Count == 0 ? "" : Switch + " " + (wanted.Count == 1 ? wanted[0].Name : Everything);

    private static IReadOnlyList<KillerApp> Named(string name) => Is(name, Everything) ? KillerApps.All : [.. KillerApps.All.Where(app => Is(name, app.Name))];
    private static bool Is(string name, string other) => string.Equals(name, other, StringComparison.OrdinalIgnoreCase);
}
