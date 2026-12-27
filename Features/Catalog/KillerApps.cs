namespace KillerSetup.Features.Catalog;

/// <summary>An app KillerSetup installs. The name is also its repository and its entry in Windows' list of
/// installed apps, and the installer is the file its GitHub releases carry.</summary>
public sealed record KillerApp(string Name, string Installer, string DescriptionKey);

public static class KillerApps
{
    public static IReadOnlyList<KillerApp> All { get; } =
    [
        new("KillerPDF", "KillerPDF.exe", "Str_App_PDF"),
        new("KillerNotes", "KillerNotes.exe", "Str_App_Notes"),
        new("KillerScan", "KillerScan.exe", "Str_App_Scan"),
        new("KillerShell", "KillerShell.exe", "Str_App_Shell"),
        new("Killendar", "Killendar.exe", "Str_App_Killendar"),
        new("KillerBench", "KillerBench.exe", "Str_App_Bench"),
        new("KillerShot", "KillerShot.exe", "Str_App_Shot"),
        new("KillerMCP", "KillerMCP-Setup.exe", "Str_App_MCP"),
    ];
}
