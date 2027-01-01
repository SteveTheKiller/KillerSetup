using System.IO;
using System.Windows.Media;
using System.Xml.Linq;
using KillerSetup.Controls;
using KillerSetup.Services;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>The window's own parts of the cut-paper look: the apps' tiles, the steps and the colors of the apps' names.</summary>
public class CutPaperTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Kit = "clr-namespace:KillerSetup.Controls";

    private static string Source()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "KillerSetup.csproj"))) folder = folder.Parent;
        return folder!.FullName;
    }

    private static XDocument Window() => XDocument.Load(Path.Combine(Source(), "Shell", "MainWindow.xaml"));

    private static XElement Resource(string key) => Window().Descendants().Single(part => (string?)part.Attribute(X + "Key") == key);

    [Fact]
    public void An_apps_tile_is_a_large_cut_piece_without_film_grain()
    {
        var tile = Resource("AppTileStyle");
        var face = Assert.Single(tile.Descendants(Kit + "CutFace"));
        Assert.Equal("True", (string?)face.Attribute("Grows"));
        Assert.DoesNotContain("GrainTileBrush", tile.ToString());
    }

    [Theory]
    [InlineData("RunRowTemplate")]
    [InlineData("AiAppRowTemplate")]
    public void A_row_that_cant_be_clicked_is_a_cut_piece_with_film_grain(string row)
    {
        var faces = Resource(row).Descendants(Kit + "CutFace").ToList();
        Assert.Equal(2, faces.Count);
        Assert.Contains("GrainTileBrush", (string?)faces[1].Attribute("Background"));
    }

    [Theory]
    [InlineData("RunRowTemplate")]
    [InlineData("AiAppRowTemplate")]
    [InlineData("AppTileStyle")]
    public void A_box_has_the_fields_color_and_edge_and_not_the_pages(string box)
    {
        var face = Resource(box).Descendants(Kit + "CutFace").First();
        Assert.Equal("{DynamicResource TextFieldBrush}", (string?)face.Attribute("Background"));
        Assert.Equal("{DynamicResource InputEdgeBrush}", (string?)face.Attribute("BorderBrush"));
        Assert.Equal("TextFieldBrush", (string?)face.Attribute(Kit + "ThemeMotif.BaseBrush"));
    }

    /// <summary>98SE and a Windows contrast theme have no such piece and show the letters.</summary>
    [Fact]
    public void KillerSetups_name_is_one_piece_and_the_letters_only_stand_in_for_it()
    {
        var names = Window().Descendants(Wpf + "TextBlock")
            .Where(text => text.Elements(Wpf + "Run").Select(run => (string?)run.Attribute("Text")).SequenceEqual(new[] { "Killer", "Setup" })).ToList();
        Assert.Equal(3, names.Count);   // the title bar's shadow and letters, and the About card's letters
        Assert.All(names, name => Assert.Contains(name.AncestorsAndSelf(), part =>
            (string?)part.Attribute(Kit + "AppMark.Plain") == "True" && part.Parent?.Name == Kit + "AppMark"));
    }

    [Fact]
    public void Each_steps_stroke_fills_its_tab()
    {
        var tabs = Window().Descendants(Kit + "SideTabFace").ToList();
        Assert.Equal(4, tabs.Count);
        Assert.All(tabs, tab =>
        {
            var stroke = tab.ElementsAfterSelf().First();
            Assert.Equal("MarkerBack", stroke.Name.LocalName);
            Assert.Equal("True", (string?)stroke.Attribute("Fills"));
            Assert.Equal("{DynamicResource StepTabHeight}", (string?)tab.Parent!.Attribute("Height"));
        });
    }

    [Theory]
    [InlineData("ShortcutsOverlay")]
    [InlineData("AboutOverlay")]
    public void A_card_over_the_window_has_the_raised_edges_of_a_pane(string overlay)
    {
        var card = Window().Descendants().Single(part => (string?)part.Attribute(X + "Name") == overlay);
        Assert.Single(card.Descendants(Wpf + "Border"), part => (string?)part.Attribute(Kit + "PaneEdge.Line") == "{DynamicResource OverlayEdgeBrush}");
        Assert.DoesNotContain(card.Descendants(), part => ((string?)part.Attribute("BorderBrush"))?.Contains("AppBorderBrush") == true);
    }

    [Fact]
    public void Everything_that_scrolls_fades_out_at_its_edges()
    {
        var viewers = Window().Descendants(Wpf + "ScrollViewer").ToList();
        Assert.NotEmpty(viewers);
        Assert.All(viewers, viewer => Assert.True((string?)viewer.Attribute("Style") == "{StaticResource ShadowScrollViewer}"
            || (string?)viewer.Attribute(Kit + "ScrollFade.Edges") == "All", "No fade: " + (string?)viewer.Attribute(X + "Name")));
    }

    [Fact]
    public void Headings_are_not_in_the_brush_face() =>
        Assert.Contains(Resource("PageHeading").Elements(Wpf + "Setter"),
            set => (string?)set.Attribute("Property") == "FontFamily" && (string?)set.Attribute("Value") == "{DynamicResource HeadingFont}");

    private static readonly string[] Apps =
        ["KillerPDF", "KillerNotes", "KillerScan", "KillerShell", "Killendar", "KillerBench", "KillerShot", "KillerMCP"];

    public static TheoryData<string> EveryApp()
    {
        var apps = new TheoryData<string>();
        foreach (string app in Apps) apps.Add(app);
        return apps;
    }

    [Theory]
    [MemberData(nameof(EveryApp))]
    public void Every_app_has_its_name_as_one_piece_with_black_words_that_can_be_read(string app)
    {
        Assert.Contains($"[\"{app}\"] = ", File.ReadAllText(Path.Combine(Source(), "Resources", "WordmarkArt.cs")));
        foreach (NamePaper paper in Enum.GetValues(typeof(NamePaper)))
            Assert.True(ColorContrast.Contrast(Color.FromRgb(8, 8, 8), NameInk.Of(app, paper)!.Value) >= 4.5, $"{app}, {paper}");
    }

    [Fact]
    public void An_app_without_a_color_keeps_the_themes() => Assert.Null(NameInk.Of("KillerSetup", NamePaper.Light));
}
