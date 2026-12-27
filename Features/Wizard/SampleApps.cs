namespace KillerSetup.Features.Wizard;

/// <summary>
/// SAMPLE DATA. A fixed list that fills the Choose apps page while the wizard's frame is built. It carries no
/// versions, sizes or download addresses, because nothing reads them yet. The real list replaces this file.
/// </summary>
public static class SampleApps
{
    public static IReadOnlyList<AppChoice> Create() =>
    [
        new("KillerPDF", "Str_App_PDF"),
        new("KillerNotes", "Str_App_Notes"),
        new("KillerScan", "Str_App_Scan"),
        new("KillerShell", "Str_App_Shell"),
        new("Killendar", "Str_App_Killendar"),
        new("KillerBench", "Str_App_Bench"),
        new("KillerShot", "Str_App_Shot"),
        new("KillerMCP", "Str_App_MCP"),
    ];
}
