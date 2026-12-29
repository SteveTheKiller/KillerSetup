using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>Every language says everything English says, with the same blanks to fill in.</summary>
public class TranslationTests
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "Strings");

    private static Dictionary<string, string> Texts(string file)
    {
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        return XDocument.Load(Path.Combine(Folder, file)).Root!.Elements().ToDictionary(text => text.Attribute(x + "Key")!.Value, text => text.Value);
    }

    private static string Blanks(string text) => string.Join(" ", Regex.Matches(text, @"\{\d+\}").Cast<Match>().Select(blank => blank.Value).Distinct().OrderBy(blank => blank));

    [Fact]
    public void Every_language_has_every_text()
    {
        var english = Texts("en-US.xaml");
        var files = Directory.GetFiles(Folder, "*.xaml").Select(file => Path.GetFileName(file)!).ToList();
        Assert.Equal(30, files.Count);
        foreach (string file in files)
        {
            var texts = Texts(file);
            Assert.Empty(english.Keys.Except(texts.Keys).Select(key => file + " lacks " + key));
            Assert.Empty(texts.Keys.Except(english.Keys).Select(key => file + " still has " + key));
            Assert.Empty(texts.Where(text => text.Value.Trim().Length == 0 || Blanks(text.Value) != Blanks(english[text.Key])).Select(text => file + " " + text.Key + ": " + text.Value));
        }
    }
}
