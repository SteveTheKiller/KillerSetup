using System.IO;
using System.Xml.Linq;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>In 98SE the page is a tab control's page, raised by two lines a side, and the open step's tab joins it. The lines are
/// the kit's RaisedEdge, and the kit's own tests check how it draws them.</summary>
public class RaisedPageTests
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XNamespace Kit = "clr-namespace:KillerSetup.Controls";

    private static XElement Pane()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "KillerSetup.csproj"))) folder = folder.Parent;
        return XDocument.Load(Path.Combine(folder!.FullName, "Shell", "MainWindow.xaml"))
            .Descendants().Single(part => (string?)part.Attribute(X + "Name") == "ContentPane");
    }

    [Fact]
    public void The_kits_raised_edge_lies_over_everything_on_the_page()
    {
        var edge = Assert.Single(Pane().Descendants(Kit + "RaisedEdge"));
        Assert.Same(Pane().Elements().Last().Name, edge.Name);
        Assert.Empty(edge.Attributes());
    }

    [Fact]
    public void The_page_has_no_sunken_line() =>
        Assert.DoesNotContain(Pane().Elements(), part => ((string?)part.Attribute("BorderBrush"))?.Contains("PaneBevel") == true);
}
