extern alias program;

using System.Windows;
using System.Windows.Media;
using Xunit;
using Accent = program::KillerSetup.Services.Accent;
using Theme = program::KillerSetup.Services.Theme;
using ThemeManager = program::KillerSetup.Services.ThemeManager;

namespace KillerSetup.Tests;

/// <summary>Whoever had a theme that is a color of another one now still sees that color after an update.</summary>
[Collection("The program")]
public class SavedThemeTests
{
    [Theory]
    [InlineData("Blood", "Bruised", "Red", "#FF240C0D")]
    [InlineData("Greed", "Bruised", "Green", "#FF002115")]
    [InlineData("Cyanotic", "Bruised", "Blue", "#FF001A28")]
    [InlineData("Malaise", "Delirium", "Teal", "#FF563343 #FF365B58")]
    [InlineData("Ectoplasm", "Delirium", "Purple", "#FF5E1764 #FF004A4C")]
    public void A_theme_that_became_a_color_of_another_keeps_that_color(string saved, string now, string color, string window) => TileButtonsTests.InProgram(() =>
    {
        // The color saved for the other themes has no say in it, and an older one for the same theme neither.
        Start(("Theme", saved), ("DarkAccent", "Purple"), (now + "Accent", "Magenta"));
        Assert.Equal((now, color, window), Shown());
        Assert.Equal(saved, ThemeManager.GetSetting("Theme"));

        // Away to another theme, and back after a restart.
        ThemeManager.Apply(Theme.Dark);
        Start();
        ThemeManager.Apply((Theme)Enum.Parse(typeof(Theme), now));
        Assert.Equal((now, color, window), Shown());
    });

    [Fact]
    public void Sepulchre_stays_teal_until_another_color_is_picked() => TileButtonsTests.InProgram(() =>
    {
        Start(("Theme", "Sepulchre"), ("DarkAccent", "Purple"), ("SepulchreAccent", ""));
        Assert.Equal("Teal", ThemeManager.AccentChoiceFor(Theme.Sepulchre).ToString());
        var teal = Shown();

        ThemeManager.ApplyAccent(Theme.Sepulchre, Accent.Red);
        Start();
        Assert.Equal("Red", ThemeManager.AccentChoiceFor(Theme.Sepulchre).ToString());
        Assert.NotEqual(teal.Window, Shown().Window);
        Assert.Equal("Purple", ThemeManager.GetSetting("DarkAccent"));
    });

    [Fact]
    public void Mourning_opens_in_purple_until_another_color_is_picked() => TileButtonsTests.InProgram(() =>
    {
        Start(("Theme", "Mourning"), ("DarkAccent", "Blue"), ("MourningAccent", ""));
        Assert.Equal("Purple", ThemeManager.AccentChoiceFor(Theme.Mourning).ToString());

        ThemeManager.ApplyAccent(Theme.Mourning, Accent.Red);
        Start();
        Assert.Equal("Red", ThemeManager.AccentChoiceFor(Theme.Mourning).ToString());
        Assert.Equal("Blue", ThemeManager.GetSetting("DarkAccent"));
    });

    /// <summary>A light color of Mourning has dark words in the window and white ones on the page, which is dark.</summary>
    [Fact]
    public void A_dark_page_in_a_light_window_has_light_words() => TileButtonsTests.InProgram(() =>
    {
        var window = new program::KillerSetup.Shell.MainWindow();
        Color Words(FrameworkElement part) => ((SolidColorBrush)part.FindResource("TextBrush")).Color;
        foreach (var accent in new[] { Accent.Red, Accent.Teal, Accent.Yellow })
        {
            Start(("Theme", "Mourning"), ("MourningAccent", accent.ToString()));
            Assert.True(Words(window).R < 0x60, $"{accent}: the window's words are {Words(window)}");
            Assert.Equal(Colors.White, Words(window.ContentPane));
            Assert.Equal(Colors.White, Words(window.AboutInfoGrid));
        }
        // And every other theme has one color for both.
        Start(("Theme", "Dark"));
        Assert.Equal(Words(window), Words(window.ContentPane));
    });

    /// <summary>Starts the look again, as the program does, with these settings saved.</summary>
    private static void Start(params (string Name, string Value)[] settings)
    {
        foreach (var (name, value) in settings) ThemeManager.SetSetting(name, value);
        ThemeManager.Initialize();
    }

    private static (string Theme, string Color, string Window) Shown() => (ThemeManager.Current.ToString(), ThemeManager.AccentChoiceFor(ThemeManager.Current).ToString(),
        Application.Current.Resources["BackgroundBrush"] switch { SolidColorBrush plain => plain.Color.ToString(), GradientBrush shaded => string.Join(" ", shaded.GradientStops.Select(stop => stop.Color)), _ => "" });
}
