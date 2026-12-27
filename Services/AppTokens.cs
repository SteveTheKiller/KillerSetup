using System.Windows;

namespace KillerSetup.Services;

/// <summary>Theme values only this window uses, with the family's numbers. Handed to ThemeManager.AppTokens at startup.</summary>
internal static class AppTokens
{
    internal static void Add(ResourceDictionary d, Theme theme, Accent accent)
    {
        bool flat = theme == Theme.SE98;
        // Lacquer at 20 for the page headings; 98SE keeps Killer Sans, bold, at 18.
        ThemeManager.SetIfAbsent(d, "HeaderFont", UiFontStack.Family(new Uri("pack://application:,,,/"),
            flat ? "/KillerSetup;component/Fonts/#Killer Sans"
                 : "/KillerSetup;component/Fonts/#Lacquer, /KillerSetup;component/Fonts/#Killer Sans UI"));
        ThemeManager.SetIfAbsent(d, "HeaderFontWeight", flat ? FontWeights.Bold : FontWeights.Normal);
        ThemeManager.SetIfAbsent(d, "HeaderFontSize", flat ? 18.0 : 20.0);
        // 98SE's caption is 22 tall, so its icon is the small one.
        ThemeManager.SetIfAbsent(d, "MainTitleIconSize", flat ? 16.0 : 27.0);
        ThemeManager.SetIfAbsent(d, "MainTitleIconMargin", flat ? new Thickness(0, 0, 4, 0) : new Thickness(8, 0, 7, 0));
        ThemeManager.SetIfAbsent(d, "FooterStatusInset", flat ? new Thickness(4, 0, 4, 0) : new Thickness(18, 0, 0, 0));
        ThemeManager.SetIfAbsent(d, "FooterVersionDividerVisibility", Visibility.Collapsed);
        // 98SE's tiles are white fields, and the frame of a ticked one lies inside their sunken edge.
        ThemeManager.SetIfAbsent(d, "FieldFaceVisibility", flat ? Visibility.Visible : Visibility.Collapsed);
        ThemeManager.SetIfAbsent(d, "TileRingMargin", new Thickness(flat ? 2 : 0));
    }
}
