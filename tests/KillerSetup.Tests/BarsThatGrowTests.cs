using System.IO;
using System.Xml.Linq;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>The title bar and the footer grow with the app size, each as one piece. What stands outside the grids that grow
/// would keep its size.</summary>
public class BarsThatGrowTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string Source(params string[] path)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "KillerSetup.csproj"))) folder = folder.Parent;
        return File.ReadAllText(Path.Combine([folder!.FullName, .. path]));
    }

    private static readonly XDocument Window = XDocument.Parse(Source("Shell", "MainWindow.xaml"));

    private static XElement Named(string name) => Window.Descendants().Single(part => (string?)part.Attribute(X + "Name") == name);

    [Theory]
    [InlineData("LogoBar", "TitleBarParts")]
    [InlineData("MinimizeBtn", "TitleBarParts")]
    [InlineData("MaximizeBtn", "TitleBarParts")]
    [InlineData("CloseBtn", "TitleBarParts")]
    [InlineData("StatusText", "FooterParts")]
    [InlineData("TotalBar", "FooterParts")]
    [InlineData("FooterCell", "FooterParts")]
    [InlineData("ResizeGripDots", "FooterGrip")]
    public void Everything_in_a_bar_is_in_a_grid_that_grows(string part, string grid) => Assert.Contains(Named(grid), Named(part).Ancestors());

    [Theory]
    [InlineData("TitleGrainBrush", "TitleBarParts")]
    [InlineData("StatusGrainBrush", "FooterParts")]
    public void A_bars_grain_keeps_its_size(string grain, string grid) => Assert.DoesNotContain(Named(grain), Named(grid).Descendants());

    [Fact]
    public void The_sunken_cell_is_drawn_on_whole_pixels()
    {
        Assert.Contains(Named("FooterParts").Descendants(), part => part.Name.LocalName == "FooterSunken");
        Assert.DoesNotContain(Window.Descendants(), part => ((string?)part.Attribute("BorderBrush"))?.Contains("FooterBevel") == true);
    }

    [Theory]
    [InlineData("TitleBarParts")]
    [InlineData("FooterParts")]
    [InlineData("FooterGrip")]
    public void The_grids_that_grow_have_no_size_of_their_own(string name)
    {
        var grid = Named(name);
        Assert.Equal("Grid", grid.Name.LocalName);
        Assert.Null(grid.Attribute("Height"));
        Assert.Null(grid.Attribute("LayoutTransform"));
    }
}
