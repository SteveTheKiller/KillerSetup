using System.Windows.Media;
using KillerSetup.Services;

namespace KillerSetup.Controls;

/// <summary>What an app's name stands on, which decides which of the app's colors its stroke has.</summary>
internal enum NamePaper { Light, Dark, Artwork }

/// <summary>The colors of an app's name: of the marker stroke behind its second word, and of the letters on that stroke.</summary>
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

    // How far a stroke is from what it lies on, in CIE Lab.
    private const double Told = 32;

    /// <summary>The stroke, and the letters where the theme doesn't name them. On a piece in nearly the same color the stroke gets
    /// lighter until it can be told apart. It never gets darker, because Light's and Trash Polka's letters are dark.</summary>
    internal static (Color Stroke, Color? Letters)? Of(string app, NamePaper paper, Color? on = null)
    {
        if (!Colors.TryGetValue(app, out var color)) return null;
        Color own = (Color)ColorConverter.ConvertFromString(paper == NamePaper.Light ? color.Ink : paper == NamePaper.Artwork ? color.Bright : color.Word), stroke = own;
        if (on is { } behind)
            for (double white = 0.1; white < 1 && ColorContrast.Apart(stroke, behind) < Told; white += 0.1)
                stroke = ColorContrast.Mix(own, Color.FromRgb(255, 255, 255), white);
        if (paper != NamePaper.Dark) return (stroke, null);
        // The wordmark pictures' own letters, as the kit gives them to a window's name.
        Color bone = Color.FromRgb(0xF0, 0xE8, 0xE2), charcoal = Color.FromRgb(0x34, 0x33, 0x2D);
        return (stroke, ColorContrast.Contrast(bone, stroke) >= 3 ? bone : charcoal);
    }
}
