using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using KillerFamily.Theming;
using KillerSetup.Services;

namespace KillerSetup.Controls;

/// <summary>
/// An app's name as its own title bar draws it: "Killer" in the typewriter face and the second word in the brush face,
/// with the theme's shadows, bevel and marker stroke, in the app's own color. 98SE's tiles are white, where half of those
/// colors can't be read, so there the word is black on the app's marker, as in Light. High Contrast gets the plain name.
/// </summary>
public sealed class AppWordmark : Grid
{
    // The two sizes of every title bar, 15 and 22.52, and the room its margins take off a line around the brush face.
    private const double Ratio = 22.52 / 15, Above = 18 / 15d, Below = 22 / 15d;
#if NET48 || WINDOWS
    private const double Lift = 5 / 15d;
#else
    // Avalonia won't make the line shorter than its margins, so its letters start higher than in WPF and are lowered instead.
    private const double Lift = -1.9 / 15;
#endif

    public static readonly DependencyProperty AppProperty = DependencyProperty.Register(
        nameof(App), typeof(string), typeof(AppWordmark), new PropertyMetadata("", (d, _) => ((AppWordmark)d).Draw()));

    /// <summary>The app's plain name, such as KillerNotes.</summary>
    public string App { get => GetValue(AppProperty) as string ?? ""; set => SetValue(AppProperty, value); }

    public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
        nameof(Size), typeof(double), typeof(AppWordmark), new PropertyMetadata(15d, (d, _) => ((AppWordmark)d).Draw()));

    /// <summary>The size of the first word; a title bar has 15.</summary>
    public double Size { get => GetValue(SizeProperty) is double size ? size : 15; set => SetValue(SizeProperty, value); }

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

    public AppWordmark()
    {
        FlowDirection = FlowDirection.LeftToRight;
        Loaded += (_, _) => { ThemeManager.ThemeChanged -= Follow; ThemeManager.ThemeChanged += Follow; Follow(); };
        Unloaded += (_, _) => ThemeManager.ThemeChanged -= Follow;
    }

    // What the lettering was drawn for: a marker of its own, or the plain name.
    private (bool Marked, bool Plain) _drawn;
    private static (bool Marked, bool Plain) Kind() =>
        ThemeManager.Current != Services.Theme.SE98 ? (false, false) : (!SystemParameters.HighContrast, SystemParameters.HighContrast);

    private void Follow()
    {
        if (_drawn == Kind()) Tint();
        else Draw();
    }

    /// <summary>Gives the lettering the app's color in place of the window's accent: on the word, or on the marker where the
    /// theme has headings on one. High Contrast keeps the system's colors.</summary>
    private void Tint()
    {
        Resources.Remove("AccentLogo");
        Resources.Remove("HeadingMarkerBrush");
        if (SystemParameters.HighContrast || !Colors.TryGetValue(App, out var color)) return;
        bool ink = _drawn.Marked || Marker.ThemeHasInk();
        bool bright = !ink && Application.Current?.TryFindResource("HeadingMarkerBrush") is SolidColorBrush;
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(ink ? color.Ink : bright ? color.Bright : color.Word));
        brush.Freeze();
        Resources[ink || bright ? "HeadingMarkerBrush" : "AccentLogo"] = brush;
    }

    /// <summary>The two words, spelled as in the app itself: the marker stroke is drawn from the spelling.</summary>
    internal static (string First, string Second) Words(string app) =>
        app.StartsWith("Killer", StringComparison.Ordinal) ? ("Killer", app.Substring(6)) : ("The ", app);

    private void Draw()
    {
        Children.Clear();
        if (string.IsNullOrEmpty(App)) return;
        _drawn = Kind();
        Tint();
        // The brush face's line is far taller than its letters, so the letters' own height counts here.
        Height = Math.Round(Size * 1.6);
        if (_drawn.Plain)
        {
            var plain = new TextBlock { Text = App, FontSize = Size, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
            plain.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
            plain.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            Children.Add(plain);
            return;
        }
        var mark = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -Above * Size, 0, -Below * Size), RenderTransform = new TranslateTransform(0, -Lift * Size) };
        mark.Children.Add(Shadow("WordmarkShadowOpacity", both: true));
        mark.Children.Add(Shadow("WordmarkAccentShadowOpacity", both: false));
        var name = Lettering(out var first, out var second);
        first.SetResourceReference(TextElement.ForegroundProperty, "TextBrush");
        second.SetResourceReference(TextElement.ForegroundProperty, _drawn.Marked ? "TextBrush" : "AccentLogo");
        // The bevel finds the marker's word itself, and ink has no bevel.
        if (_drawn.Marked) Marker.FindWordmark(name);
        else Bevel.SetEnabled(name, true);
        mark.Children.Add(name);
        Children.Add(mark);
    }

    private TextBlock Shadow(string opacity, bool both)
    {
        var text = Lettering(out var first, out var second);
        text.Margin = new Thickness(1, 2, 0, 0);
        text.IsHitTestVisible = false;
        text.Effect = new BlurEffect { Radius = 3 };
        var black = new SolidColorBrush(Color.FromArgb(0xD8, 0, 0, 0));
        first.Foreground = both ? black : Brushes.Transparent;
        second.Foreground = black;
        text.SetResourceReference(OpacityProperty, opacity);
        return text;
    }

    private TextBlock Lettering(out Run first, out Run second)
    {
        var (one, two) = Words(App);
        first = new Run(one);
        second = new Run(two) { FontSize = Size * Ratio };
        var text = new TextBlock { FontSize = Size };
        text.Inlines!.Add(first);
        text.Inlines.Add(second);
        text.SetResourceReference(TextBlock.FontFamilyProperty, "WordmarkFont");
        second.SetResourceReference(TextElement.FontFamilyProperty, "WordmarkAccentFont");
        return text;
    }
}
