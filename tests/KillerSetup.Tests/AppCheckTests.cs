using System.Net;
using KillerSetup.Features.Catalog;
using KillerSetup.Features.Wizard;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>From what Windows lists and what GitHub says to the rows on the Choose apps page.</summary>
public class AppCheckTests
{
    private static AppChoice Row(string name = "KillerPDF") => new(new KillerApp(name, name + ".exe", "text"));

    private static HttpResponseMessage Release(string tag, string app = "KillerPDF") => new(HttpStatusCode.OK)
    {
        Content = new StringContent($$"""{"tag_name":"{{tag}}","draft":false,"prerelease":false,"assets":[{"name":"{{app}}.exe"}]}"""),
    };

    [Fact]
    public async Task A_system_that_is_slow_to_answer_does_not_hold_the_window()
    {
        using var answers = new ManualResetEventSlim();
        var row = Row();

        var check = AppCheck.RunAsync([row], (_, everyone) => { answers.Wait(); return everyone ? null : "2.0.0"; }, new GitHubReleases(new FakeGitHub(_ => Release("v2.0.1"))));

        Assert.False(check.IsCompleted);
        answers.Set();
        await check;
        Assert.Equal(AppState.Update, row.State);
    }

    private static Func<string, bool, string?> Windows(string? allUsers = null, string? justMe = null) =>
        (_, machine) => machine ? allUsers : justMe;

    private static Task<CheckFailure?> Check(AppChoice row, Func<string, bool, string?> windows, Func<HttpRequestMessage, HttpResponseMessage> gitHub) =>
        AppCheck.RunAsync([row], windows, new GitHubReleases(new FakeGitHub(gitHub)));

    [Fact]
    public async Task An_older_installed_app_is_ticked_and_shows_both_versions()
    {
        var row = Row();

        Assert.Null(await Check(row, Windows(allUsers: "1.9.0"), _ => Release("v1.10.0")));

        Assert.Equal(AppState.Update, row.State);
        Assert.Equal("1.9.0", row.InstalledText);
        Assert.Equal("1.10.0", row.LatestText);
        Assert.True(row.CanChoose);
        Assert.True(row.IsChosen);
    }

    [Fact]
    public async Task An_app_that_is_not_there_can_be_ticked_but_is_not_ticked_for_you()
    {
        var row = Row();

        await Check(row, Windows(), _ => Release("v2.0.1"));

        Assert.Equal(AppState.New, row.State);
        Assert.True(row.CanChoose);
        Assert.False(row.IsChosen);
    }

    [Theory]
    [InlineData("2.0.1")]
    [InlineData("2.0.1.0")]
    [InlineData("2.1.0")]
    public async Task An_app_that_is_current_or_newer_has_nothing_to_tick(string installed)
    {
        var row = Row();

        await Check(row, Windows(justMe: installed), _ => Release("v2.0.1"));

        Assert.Equal(AppState.Current, row.State);
        Assert.False(row.CanChoose);
        Assert.False(row.IsChosen);
    }

    [Fact]
    public async Task An_app_with_nothing_to_do_cannot_be_ticked()
    {
        AppChoice checking = Row(), current = Row();
        await Check(current, Windows(justMe: "2.0.1"), _ => Release("v2.0.1"));

        checking.IsChosen = current.IsChosen = true;

        Assert.False(checking.IsChosen);
        Assert.False(current.IsChosen);
    }

    [Fact]
    public async Task With_two_copies_both_are_found()
    {
        var row = Row();

        await Check(row, Windows(allUsers: "2.0.1", justMe: "1.8.0"), _ => Release("v2.0.1"));

        Assert.Equal("1.8.0", row.InstalledText);
        Assert.Equal(AppState.Twice, row.State);
        Assert.Equal([new InstalledCopy(new Version(2, 0, 1), true), new InstalledCopy(new Version(1, 8, 0), false)], row.Copies);
    }

    [Fact]
    public async Task Offline_still_shows_what_is_installed_and_offers_nothing()
    {
        var row = Row();

        var failure = await Check(row, Windows(allUsers: "1.9.0"), _ => throw new HttpRequestException("", new WebException("", WebExceptionStatus.NameResolutionFailure)));

        Assert.Equal(CheckFailure.Offline, failure);
        Assert.Equal(AppState.InstalledUnknown, row.State);
        Assert.Equal("1.9.0", row.InstalledText);
        Assert.False(row.CanChoose);
    }

    [Fact]
    public async Task Until_GitHub_answers_a_tile_says_it_is_checking()
    {
        AppChoice here = Row(), gone = Row("KillerNotes");
        Assert.Equal(AppState.NewChecking, here.State);

        var answer = new TaskCompletionSource<bool>();
        var releases = new GitHubReleases(new FakeGitHub(_ => Release("v2.0.1")) { Wait = answer.Task });
        var known = new TaskCompletionSource<bool>();
        gone.PropertyChanged += (_, _) => known.TrySetResult(true);
        var check = AppCheck.RunAsync([here, gone], (app, everyone) => app == "KillerPDF" && !everyone ? "2.0.1" : null, releases);
        await known.Task;

        Assert.Equal(AppState.InstalledChecking, here.State);
        Assert.Equal(AppState.NewChecking, gone.State);
        answer.SetResult(true);
        await check;
        Assert.Equal(AppState.Current, here.State);
        Assert.Equal(AppState.NewUnknown, gone.State);
    }

    [Fact]
    public async Task Trying_again_asks_only_for_what_is_missing_and_keeps_your_ticks()
    {
        AppChoice pdf = Row(), notes = Row("KillerNotes");
        bool down = true;
        var gitHub = new FakeGitHub(asked => asked.RequestUri!.AbsolutePath.Contains("KillerPDF") ? Release("v2.0.1")
            : down ? throw new HttpRequestException("", new WebException("", WebExceptionStatus.ConnectFailure)) : Release("v2.0.1", "KillerNotes"));
        var releases = new GitHubReleases(gitHub);

        Assert.Equal(CheckFailure.Offline, await AppCheck.RunAsync([pdf, notes], Windows(allUsers: "1.0.0"), releases));
        pdf.IsChosen = false;
        down = false;
        gitHub.Asked.Clear();

        Assert.Null(await AppCheck.RunAsync([pdf, notes], Windows(allUsers: "1.0.0"), releases));
        Assert.Single(gitHub.Asked);
        Assert.False(pdf.IsChosen);
        Assert.True(notes.IsChosen);
    }

    [Fact]
    public void Every_app_has_its_own_name_and_an_installer_that_is_not_the_portable_one()
    {
        Assert.Equal(KillerApps.All.Count, KillerApps.All.Select(app => app.Name).Distinct().Count());
        Assert.All(KillerApps.All, app => Assert.True(app.Installer == app.Name + ".exe" || app.Installer == app.Name + "-Setup.exe"));
    }
}
