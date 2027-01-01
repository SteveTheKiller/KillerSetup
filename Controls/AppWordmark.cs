using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using KillerFamily.Controls;
using KillerFamily.Theming;
using KillerSetup.Services;

namespace KillerSetup.Controls;

/// <summary>
/// An app's name as its own title bar draws it: black words on a stroke in the app's own color, with a light border and a shadow
/// (AppMark). A contrast theme has no such piece and shows letters: "Killer" in the typewriter face and the second word in the brush
/// face. 98SE in High Contrast gets the plain name.
/// </summary>
public sealed class AppWordmark : Grid
{
    // The two sizes of every title bar, 15 and 22.52, and the room its margins take off a line around the brush face.
    private const double TitleSize = 15, Ratio = 22.52 / 15, Above = 18 / 15d, Below = 22 / 15d;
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
        nameof(Size), typeof(double), typeof(AppWordmark), new PropertyMetadata(TitleSize, (d, _) => ((AppWordmark)d).Draw()));

    /// <summary>The size of the first word; a title bar has 15.</summary>
    public double Size { get => GetValue(SizeProperty) is double size ? size : TitleSize; set => SetValue(SizeProperty, value); }

    public AppWordmark()
    {
        FlowDirection = FlowDirection.LeftToRight;
        // Exposure's white letters are for its own dark stroke. These strokes are bright, so here they stay black.
        Resources["WordmarkNameBrush"] = false;
        Loaded += (_, _) => { Leave(); ThemeManager.ThemeChanged += Follow; SystemParameters.StaticPropertyChanged += ContrastChanged; Follow(); };
        Unloaded += (_, _) => Leave();
    }

    private void Leave()
    {
        ThemeManager.ThemeChanged -= Follow;
        SystemParameters.StaticPropertyChanged -= ContrastChanged;
    }

    // A contrast theme goes on and off without a change of our own theme.
    private void ContrastChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast)) Follow();
    }

    // Whether the letters are the plain name.
    private bool _plain;
    private static bool IsPlain() => ThemeManager.Current == Services.Theme.SE98 && SystemParameters.HighContrast;

    private void Follow()
    {
        if (_plain == IsPlain()) Tint();
        else Draw();
    }

    /// <summary>Gives the stroke the app's color in place of the window's accent, which 98SE has under a name of its own. High Contrast
    /// keeps the system's colors.</summary>
    private void Tint()
    {
        Resources.Remove("HeadingMarkerBrush");
        Resources.Remove("CaptionLightBrush");
        if (SystemParameters.HighContrast) return;
        // The names stand on the page, which is dark in the light windows that have panes in colors of their own.
        bool dark = Application.Current?.TryFindResource("PaneResources") is ResourceDictionary { Count: > 0 };
        var paper = ThemeManager.Current == Services.Theme.SE98 || Marker.ThemeHasInk() && !dark ? NamePaper.Light : ThemeManager.Current is Services.Theme.TrashPolka or Services.Theme.Exposure ? NamePaper.Artwork : NamePaper.Dark;
        if (NameInk.Of(App, paper) is not { } color) return;
        var stroke = new SolidColorBrush(color);
        stroke.Freeze();
        Resources["HeadingMarkerBrush"] = Resources["CaptionLightBrush"] = stroke;
    }

    /// <summary>The two words, spelled as in the app itself: the marker stroke is drawn from the spelling.</summary>
    internal static (string First, string Second) Words(string app) =>
        app.StartsWith("Killer", StringComparison.Ordinal) ? ("Killer", app.Substring(6)) : ("The ", app);

    private void Draw()
    {
        Children.Clear();
        if (string.IsNullOrEmpty(App)) return;
        _plain = IsPlain();
        Tint();
        // The brush face's line is far taller than its letters, so the letters' own height counts here.
        Height = Math.Round(Size * 1.6);
        // The artwork's words are wider than the letters of a title bar. At 17 to 1 they are as wide.
        var mark = new AppMark { Shows = AppMarkPart.Words, Scale = Size / 17, Called = App };
        if (WordmarkArt.Apps.TryGetValue(App, out var art)) mark.Mark = art;
        FrameworkElement letters = _plain ? PlainName() : Letters();
        AppMark.SetPlain(letters, true);
        mark.Children.Add(letters);
        Children.Add(mark);
    }

    private TextBlock PlainName()
    {
        var plain = new TextBlock { Text = App, FontSize = Size, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
        plain.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont");
        plain.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        return plain;
    }

    private Grid Letters()
    {
        var mark = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -Above * Size, 0, -Below * Size), RenderTransform = new TranslateTransform(0, -Lift * Size) };
        mark.Children.Add(Shadow("WordmarkShadowOpacity", both: true));
        mark.Children.Add(Shadow("WordmarkAccentShadowOpacity", both: false));
        var name = Lettering(out var first, out var second);
        first.SetResourceReference(TextElement.ForegroundProperty, "TextBrush");
        second.SetResourceReference(TextElement.ForegroundProperty, "AccentLogo");
        Bevel.SetEnabled(name, true);
        mark.Children.Add(name);
        return mark;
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
