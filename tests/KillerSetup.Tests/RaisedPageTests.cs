using System.IO;
using System.Xml.Linq;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>In 98SE the page is a tab control's page, raised by two lines a side, and the open step's tab joins it. The lines are
/// KillerScan's: white and light gray at the top and left, black and dark gray at the right and foot.</summary>
public class RaisedPageTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement Pane()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "KillerSetup.csproj"))) folder = folder.Parent;
        return XDocument.Load(Path.Combine(folder!.FullName, "Shell", "MainWindow.xaml"))
            .Descendants().Single(part => (string?)part.Attribute(X + "Name") == "ContentPane");
    }

    [Theory]
    [InlineData("BevelLightBrush", "1,1,0,0", null)]
    [InlineData("BevelInnerLightBrush", "1,1,0,0", "1")]
    [InlineData("BevelDarkBrush", "0,0,1,1", "1")]
    [InlineData("BevelOuterDarkBrush", "0,0,1,1", null)]
    public void The_page_has_both_raised_lines(string brush, string sides, string? inside)
    {
        var line = Assert.Single(Pane().Elements().Last().Elements(), part => (string?)part.Attribute("BorderBrush") == "{DynamicResource " + brush + "}");
        Assert.Equal(sides, (string?)line.Attribute("BorderThickness"));
        Assert.Equal(inside, (string?)line.Attribute("Margin"));
    }

    [Fact]
    public void Only_98SE_draws_them_over_everything_and_they_take_no_clicks()
    {
        var edge = Pane().Elements().Last();
        Assert.Equal("{DynamicResource RetroTabJoinVisibility}", (string?)edge.Attribute("Visibility"));
        Assert.Equal("False", (string?)edge.Attribute("IsHitTestVisible"));
    }

    [Fact]
    public void The_page_has_no_sunken_line() =>
        Assert.DoesNotContain(Pane().Elements(), part => ((string?)part.Attribute("BorderBrush"))?.Contains("PaneBevel") == true);
}
