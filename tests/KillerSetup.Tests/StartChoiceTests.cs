using System.Net;
using KillerSetup.Features.Catalog;
using KillerSetup.Features.Wizard;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>An app's own site offers KillerSetup with that app already ticked.</summary>
public class StartChoiceTests
{
    [Theory]
    [InlineData(@"C:\Users\someone\Downloads\KillerSetup-KillerPDF.exe", "KillerPDF")]
    [InlineData(@"C:\Users\someone\Downloads\KillerSetup-KillerPDF (1).exe", "KillerPDF")]   // a browser's second copy
    [InlineData(@"C:\Users\someone\Downloads\KillerSetup-KillerPDF(2).exe", "KillerPDF")]
    [InlineData(@"C:\x\killersetup-killendar.EXE", "Killendar")]
    [InlineData(@"C:\x\KillerSetup.exe", null)]
    [InlineData(@"C:\x\KillerSetup (1).exe", null)]
    [InlineData(@"C:\x\KillerSetup-.exe", null)]
    [InlineData(@"C:\x\KillerSetup-Notepad.exe", null)]
    [InlineData(@"C:\x\KillerSetup-KillerPDFs.exe", null)]
    [InlineData(@"C:\x\KillerSetup-Allx.exe", null)]
    [InlineData(@"C:\KillerSetup-KillerPDF\setup.exe", null)]
    public void The_files_own_name_says_which(string file, string? app) =>
        Assert.Equal(app is null ? [] : new[] { app }, StartChoice.From(file, []).Select(wanted => wanted.Name));

    [Theory]
    [InlineData(@"C:\x\KillerSetup-All.exe")]
    [InlineData(@"C:\x\KillerSetup-All (1).exe")]
    [InlineData(@"C:\x\killersetup-all(2).exe")]
    [InlineData(@"C:\x\KillerSetup.exe", "--app", "All")]
    public void The_name_All_means_every_app(string file, params string[] arguments) =>
        Assert.Equal(KillerApps.All, StartChoice.From(file, arguments));

    [Fact]
    public void The_switch_says_which_and_comes_before_the_name()
    {
        Assert.Equal("KillerNotes", StartChoice.From(@"C:\x\KillerSetup-KillerPDF.exe", ["--app", "killernotes"]).Single().Name);
        Assert.Empty(StartChoice.From(@"C:\x\KillerSetup.exe", ["--app", "notepad"]));
        Assert.Empty(StartChoice.From(@"C:\x\KillerSetup.exe", ["--app"]));
    }

    [Theory]
    [InlineData("KillerSetup-All.exe", "--app All")]
    [InlineData("KillerSetup-KillerPDF.exe", "--app KillerPDF")]
    [InlineData("KillerSetup.exe", "")]
    public void A_copy_that_is_started_again_is_told_the_same(string file, string arguments) =>
        Assert.Equal(arguments, StartChoice.Arguments(StartChoice.From(file, [])));

    [Theory]
    [InlineData(null, AppState.New, true)]
    [InlineData("2.0.0", AppState.Update, true)]
    [InlineData("2.0.1", AppState.Current, false)]
    public async Task It_is_ticked_when_there_is_something_to_do_and_no_other_new_app_is(string? installed, AppState state, bool ticked)
    {
        AppChoice wanted = new(new("KillerPDF", "KillerPDF.exe", "text")) { IsWanted = true }, other = new(new("KillerScan", "KillerScan.exe", "text"));
        var gitHub = new FakeGitHub(_ => new(HttpStatusCode.OK) { Content = new StringContent("""{"tag_name":"v2.0.1","assets":[{"name":"KillerPDF.exe","size":5},{"name":"KillerScan.exe","size":5}]}""") });

        await AppCheck.RunAsync([wanted, other], (app, everyone) => app == "KillerPDF" && !everyone ? installed : null, new GitHubReleases(gitHub));

        Assert.Equal(state, wanted.State);
        Assert.Equal(ticked, wanted.IsChosen);
        Assert.False(other.IsChosen);
    }

    [Fact]
    public void With_an_app_in_mind_the_wizard_opens_on_the_list()
    {
        Assert.Equal(SetupPage.ChooseApps, new SetupFlow([new(new("KillerPDF", "KillerPDF.exe", "text")) { IsWanted = true }]).Page);
        Assert.Equal(SetupPage.Welcome, new SetupFlow([new(new("KillerPDF", "KillerPDF.exe", "text"))]).Page);
    }
}
