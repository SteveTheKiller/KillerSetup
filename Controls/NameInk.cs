using System.Windows.Media;

namespace KillerSetup.Controls;

/// <summary>What theme an app's name is drawn in, which decides which of the app's colors its stroke has.</summary>
internal enum NamePaper { Light, Dark, Artwork }

/// <summary>The color of the stroke behind an app's name. The words on it are black in every theme.</summary>
internal static class NameInk
{
    // Each app's own wordmark color, as in its README and on the sites, the ink its marker has on Light, and the brighter one
    // on Trash Polka, which is that accent in Black.
    private static readonly Dictionary<string, (string Word, string Ink, string Bright)> Colors = new()
    {
        ["KillerPDF"] = ("#1EA54C", "#6BE45C", "#00FF66"),
        ["KillerNotes"] = ("#B829FF", "#BB80FF", "#BD37FF"),
        ["KillerScan"] = ("#E8962C", "#FF9F33", "#FF910A"),
        ["KillerShell"] = ("#50AEE8", "#5CC4FF", "#298DFF"),
        ["Killendar"] = ("#DD504B", "#FF6F61", "#FF2929"),
        ["KillerBench"] = ("#EAD900", "#FFE81A", "#FFEB00"),
        ["KillerShot"] = ("#0AFFE7", "#38DCCB", "#0AFFE7"),
        ["KillerMCP"] = ("#FF2BBD", "#FF7AD0", "#FF2BBD"),
    };

    /// <summary>The app's stroke, or null for a name without a color of its own.</summary>
    internal static Color? Of(string app, NamePaper paper)
    {
        if (!Colors.TryGetValue(app, out var color)) return null;
        return (Color)ColorConverter.ConvertFromString(paper == NamePaper.Light ? color.Ink : paper == NamePaper.Artwork ? color.Bright : color.Word);
    }
}
