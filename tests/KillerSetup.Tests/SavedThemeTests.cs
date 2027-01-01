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
    [InlineData("Blood", "Red", "#FF240C0D")]
    [InlineData("Greed", "Green", "#FF002115")]
    [InlineData("Cyanotic", "Blue", "#FF001A28")]
    public void A_theme_that_became_a_color_of_Bruised_keeps_that_color(string saved, string color, string window) => TileButtonsTests.InProgram(() =>
    {
        // The color saved for the other themes has no say in it, and an older one for Bruised neither.
        Start(("Theme", saved), ("DarkAccent", "Purple"), ("BruisedAccent", "Magenta"));
        Assert.Equal(("Bruised", color, window), Shown());
        Assert.Equal(saved, ThemeManager.GetSetting("Theme"));

        // Away to another theme, and back after a restart.
        ThemeManager.Apply(Theme.Dark);
        Start();
        ThemeManager.Apply((Theme)Enum.Parse(typeof(Theme), "Bruised"));
        Assert.Equal(("Bruised", color, window), Shown());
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

    /// <summary>Starts the look again, as the program does, with these settings saved.</summary>
    private static void Start(params (string Name, string Value)[] settings)
    {
        foreach (var (name, value) in settings) ThemeManager.SetSetting(name, value);
        ThemeManager.Initialize();
    }

    private static (string Theme, string Color, string Window) Shown() => (ThemeManager.Current.ToString(), ThemeManager.AccentChoiceFor(ThemeManager.Current).ToString(),
        Application.Current.Resources["BackgroundBrush"] switch { SolidColorBrush plain => plain.Color.ToString(), GradientBrush shaded => string.Join(" ", shaded.GradientStops.Select(stop => stop.Color)), _ => "" });
}
