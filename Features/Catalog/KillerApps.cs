namespace KillerSetup.Features.Catalog;

/// <summary>An app KillerSetup installs. The name is also its repository and its entry in Windows' list of
/// installed apps, and the installer is the file its GitHub releases carry.</summary>
public sealed record KillerApp(string Name, string Installer, string DescriptionKey, bool NeedsNet10 = false);

public static class KillerApps
{
    public static IReadOnlyList<KillerApp> All { get; } =
    [
        new("KillerPDF", "KillerPDF.exe", "Str_App_PDF", NeedsNet10: true),
        new("KillerNotes", "KillerNotes.exe", "Str_App_Notes"),
        new("KillerScan", "KillerScan.exe", "Str_App_Scan"),
        new("KillerShell", "KillerShell.exe", "Str_App_Shell"),
        new("Killendar", "Killendar.exe", "Str_App_Killendar"),
        new("KillerBench", "KillerBench.exe", "Str_App_Bench", NeedsNet10: true),
        new("KillerShot", "KillerShot.exe", "Str_App_Shot", NeedsNet10: true),
        new("KillerMCP", "KillerMCP-Setup.exe", "Str_App_MCP", NeedsNet10: true),
    ];
}
