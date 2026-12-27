using System.Text.RegularExpressions;
using KillerSetup.Features.Catalog;

namespace KillerSetup.Features.Wizard;

/// <summary>The app that is ticked at the start. An app's site offers this same program under a name of its own, such as
/// KillerSetup-KillerPDF.exe. The name decides the tick and nothing else.</summary>
public static class StartChoice
{
    internal const string Switch = "--app";

    /// <param name="file">The path this program was started from.</param>
    public static KillerApp? From(string file, IReadOnlyList<string> arguments)
    {
        int at = arguments.ToList().IndexOf(Switch);
        if (at >= 0) return at + 1 < arguments.Count ? Named(arguments[at + 1]) : null;

        string name = file.Substring(file.LastIndexOfAny(['\\', '/']) + 1);
        // A browser puts a number behind the name of a second download.
        var match = Regex.Match(name, @"^KillerSetup-([a-z]+)(-x86_64)?\s?(\(\d+\))?\.(exe|AppImage)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? Named(match.Groups[1].Value) : null;
    }

    private static KillerApp? Named(string name) => KillerApps.All.FirstOrDefault(app => string.Equals(app.Name, name, StringComparison.OrdinalIgnoreCase));
}
