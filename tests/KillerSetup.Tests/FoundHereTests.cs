using KillerSetup.Features.Catalog;
using KillerSetup.Features.Wizard;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>What the Welcome page says is on this computer.</summary>
public class FoundHereTests
{
    private static AppChoice App(string name, bool net10 = false) => new(new(name, name + ".exe", "about", NeedsNet10: net10));
    private static InstalledCopy Copy(bool everyone = false) => new(new(2, 0, 0), everyone);

    [Fact]
    public void Nothing_is_said_until_every_app_was_looked_for()
    {
        AppChoice pdf = App("KillerPDF", net10: true), notes = App("KillerNotes");
        pdf.Found([]);
        Assert.Null(FoundHere.In([pdf, notes], hasNet10: false));

        notes.Found([]);

        Assert.Empty(FoundHere.In([pdf, notes], hasNet10: false)!.Apps);
    }

    [Fact]
    public void It_names_only_the_apps_that_are_here_and_an_app_that_is_here_twice_once()
    {
        AppChoice pdf = App("KillerPDF"), notes = App("KillerNotes"), scan = App("KillerScan");
        pdf.Found([Copy()]);
        notes.Found([]);
        scan.Found([Copy(everyone: true), Copy()]);

        Assert.Equal([pdf, scan], FoundHere.In([pdf, notes, scan], hasNet10: false)!.Apps);
    }

    /// <summary>On Linux each app carries what it runs on.</summary>
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, false, null)]
    public void NET_10_is_named_only_where_an_app_needs_it(bool needed, bool there, bool? said)
    {
        var app = App("KillerPDF", net10: needed);
        app.Found([]);

        Assert.Equal(said, FoundHere.In([app], there)!.HasNet10);
    }
}
