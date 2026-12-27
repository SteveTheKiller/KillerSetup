using KillerSetup.Services;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>The program that gets administrator rights starts from a folder where nothing was planted.</summary>
public sealed class OwnCopyTests : IDisposable
{
    private readonly string _downloads = Path.Combine(Path.GetTempPath(), "KillerSetup.Tests-" + Guid.NewGuid().ToString("N"));

    public OwnCopyTests() => Directory.CreateDirectory(_downloads);
    public void Dispose() => Directory.Delete(_downloads, recursive: true);

    [Fact]
    public void It_is_alone_with_plain_settings_and_nobody_can_change_either()
    {
        string program = Path.Combine(_downloads, "KillerSetup (1).exe"), folder = Path.Combine(_downloads, "own");
        File.WriteAllText(program, "the program");
        File.WriteAllText(program + ".config", "planted");
        File.WriteAllText(Path.Combine(_downloads, "KillerSetup.exe.config"), "planted");

        using (var copy = new OwnCopy(program, folder))
        {
            Assert.Equal("the program", File.ReadAllText(copy.Program));
            Assert.Equal([copy.Program, copy.Program + ".config"], Directory.GetFiles(folder).OrderBy(file => file));
            Assert.DoesNotContain("planted", File.ReadAllText(copy.Program + ".config"));
            foreach (string file in Directory.GetFiles(folder))
            {
                Assert.Throws<IOException>(() => File.WriteAllText(file, "other"));
                Assert.Throws<IOException>(() => File.Delete(file));
            }
        }
        Assert.False(Directory.Exists(folder));
    }
}
