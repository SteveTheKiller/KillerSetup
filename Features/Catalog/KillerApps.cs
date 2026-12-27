namespace KillerSetup.Features.Catalog;

/// <summary>An app KillerSetup installs. The name is also its repository and its entry in Windows' list of
/// installed apps, and the installer is the file its GitHub releases carry.</summary>
/// <param name="UpdatesWhileOpen">Its installer copes with a running copy: it puts the new version beside it, or ends
/// KillerMCP, which has no window and nothing unsaved.</param>
/// <param name="IsPackage">The system's package manager installs it, always for every account.</param>
/// <param name="OneAccountOnly">Its installer never installs for everyone.</param>
/// <param name="OldOneRunsOn">An update replaces the file, and a running copy goes on undisturbed with the old one.</param>
/// <param name="WithoutFile">What it means when the installer isn't among the published files. Null where every app has one,
/// so its absence is a failed check.</param>
public sealed record KillerApp(string Name, string Installer, string DescriptionKey, bool NeedsNet10 = false, bool UpdatesWhileOpen = false,
    bool IsPackage = false, bool OneAccountOnly = false, bool OldOneRunsOn = false, MissingBuild? WithoutFile = null);

/// <summary>Version: there is none for this system yet. AppImage: there is one, and it needs a package manager.</summary>
public enum MissingBuild { Version, AppImage }

public static class KillerApps
{
    public static IReadOnlyList<KillerApp> All { get; } =
    [
        new("KillerPDF", "KillerPDF.exe", "Str_App_PDF", NeedsNet10: true),
        new("KillerNotes", "KillerNotes.exe", "Str_App_Notes"),
        new("KillerScan", "KillerScan.exe", "Str_App_Scan", UpdatesWhileOpen: true),
        new("KillerShell", "KillerShell.exe", "Str_App_Shell", UpdatesWhileOpen: true),
        new("Killendar", "Killendar.exe", "Str_App_Killendar", UpdatesWhileOpen: true),
        new("KillerBench", "KillerBench.exe", "Str_App_Bench", NeedsNet10: true),
        new("KillerShot", "KillerShot.exe", "Str_App_Shot", NeedsNet10: true, UpdatesWhileOpen: true),
        new("KillerMCP", "KillerMCP-Setup.exe", "Str_App_MCP", NeedsNet10: true, UpdatesWhileOpen: true, OneAccountOnly: true),
    ];
}
