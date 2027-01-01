using System.Windows;
using System.Windows.Media;

namespace KillerSetup.Services;

/// <summary>Theme values only this window uses, with the family's numbers. Handed to ThemeManager at startup.</summary>
internal static class AppTokens
{
    /// <summary>The words and the box of an app's tile. A ticked one is a cut piece in the selection's color, and its box is filled with
    /// the color of the words there, so the check has the selection's own. Run on a finished theme.</summary>
    internal static void Derive(ResourceDictionary d, Theme theme, Accent accent)
    {
        bool cut = d["CutPaper"] is true;
        d["TileHoverMutedBrush"] = d[cut ? "TextBrush" : "MutedTextBrush"];
        d["TileTickedTextBrush"] = d[cut ? "SelectionFg" : "TextBrush"];
        d["TileTickedMutedBrush"] = d[cut ? "SelectionFg" : "MutedTextBrush"];
        d["TileTickedBoxBrush"] = d[cut ? "SelectionFg" : "CheckBoxCheckedBackgroundBrush"];
        d["TileTickedBoxEdgeBrush"] = d[cut ? "SelectionFg" : "CheckBoxCheckedBorderBrush"];
        d["TileTickedCheckBrush"] = d[cut ? "SelectionBg" : "CheckBoxCheckBrush"];
        // A tile has the fields' color, where the usual edge of an empty box can hardly be seen.
        d["TileBoxEdgeBrush"] = d["CheckBoxBorderBrush"];
        if (cut && d["CheckBoxBorderBrush"] is SolidColorBrush edge && d["TextFieldBrush"] is SolidColorBrush field)
        {
            var seen = new SolidColorBrush(ColorContrast.ReadableOn(edge.Color, field.Color, 3));
            seen.Freeze();
            d["TileBoxEdgeBrush"] = seen;
        }
        // An AI app that isn't here: fainter, and still 4.5 to 1 on its row in every theme that is cut from paper.
        d["MissingAppOpacity"] = cut ? 0.7 : 0.5;
    }

    internal static void Add(ResourceDictionary d, Theme theme, Accent accent)
    {
        bool flat = theme == Theme.SE98;
        // The page headings.
        ThemeManager.SetIfAbsent(d, "HeaderFontWeight", flat ? FontWeights.Bold : FontWeights.SemiBold);
        // A step's number stands past the ragged start of the open tab's stroke. 98SE has no stroke.
        ThemeManager.SetIfAbsent(d, "StepInset", new Thickness(flat ? 10 : 15, 0, 0, 0));
        // A step's tab is as high as the family's side tabs (SideTabHeight), and 98SE keeps its own height.
        ThemeManager.SetIfAbsent(d, "StepTabHeight", flat ? 33.0 : 30.0);
        // 98SE's caption is 22 tall, so its icon is the small one.
        ThemeManager.SetIfAbsent(d, "MainTitleIconSize", flat ? 16.0 : 27.0);
        ThemeManager.SetIfAbsent(d, "MainTitleIconMargin", flat ? new Thickness(0, 0, 4, 0) : new Thickness(8, 0, 7, 0));
        ThemeManager.SetIfAbsent(d, "FooterStatusInset", flat ? new Thickness(4, 0, 4, 0) : new Thickness(18, 0, 0, 0));
        ThemeManager.SetIfAbsent(d, "FooterVersionDividerVisibility", Visibility.Collapsed);
        // 98SE's tiles are white fields, and the frame of a ticked one lies inside their sunken edge.
        ThemeManager.SetIfAbsent(d, "FieldFaceVisibility", flat ? Visibility.Visible : Visibility.Collapsed);
        ThemeManager.SetIfAbsent(d, "TileRingMargin", new Thickness(flat ? 2 : 0));
        // A drip hangs below some names, so they stand a little higher over the words below them.
        ThemeManager.SetIfAbsent(d, "TileNameMargin", flat ? new Thickness(0) : new Thickness(0, -3, 0, 3));
    }
}
