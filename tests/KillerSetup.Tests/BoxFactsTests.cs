using System.Net;
using KillerSetup.Features.Catalog;
using KillerSetup.Features.Wizard;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>The lines under the box: each one shows only when it is true for the ticked apps.</summary>
public class BoxFactsTests
{
    private const long MB = 1024 * 1024;

    private static async Task<AppChoice> App(string? forEveryone = null, string? forMe = null, long? size = 5 * MB, bool needsNet10 = false)
    {
        var app = new AppChoice(new KillerApp("Any", "Any.exe", "text", needsNet10));
        string asset = size is null ? """{"name":"Any.exe"}""" : $$"""{"name":"Any.exe","size":{{size}}}""";
        string release = $$"""{"tag_name":"v2.0.0","assets":[{"name":"Other.exe","size":999999999},{{asset}}]}""";
        await AppCheck.RunAsync([app], (_, everyone) => everyone ? forEveryone : forMe,
            new GitHubReleases(new FakeGitHub(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(release) })));
        return app;
    }

    private static string[] Lines(bool net10Missing, params AppChoice[] chosen) =>
        [.. BoxFacts.For(chosen, net10Missing).Select(fact => fact.Key + (fact.Megabytes is { } size ? " " + size : ""))];

    [Fact]
    public void An_empty_box_says_how_to_fill_it() => Assert.Equal(["Empty"], Lines(net10Missing: true));

    [Fact]
    public void An_empty_box_says_nothing_when_no_app_can_be_ticked() => Assert.Empty(BoxFacts.For([], net10Missing: true, canTick: false));

    [Fact]
    public async Task The_download_is_the_installers_of_the_ticked_apps_together() =>
        Assert.Equal(["Size 12"], Lines(false, await App(size: 7 * MB), await App(size: 5 * MB)));

    [Fact]
    public async Task A_small_download_is_never_zero() => Assert.Equal(["Size 1"], Lines(false, await App(size: 1000)));

    [Fact]
    public async Task No_size_is_named_when_GitHub_left_one_out() => Assert.Empty(Lines(false, await App(size: null), await App()));

    [Fact]
    public async Task Missing_NET_10_is_named_with_the_permission_it_needs() =>
        Assert.Equal(["Size 5", "Net10", "Permission"], Lines(true, await App(needsNet10: true)));

    [Fact]
    public async Task NET_10_is_not_named_when_it_is_there_or_nothing_ticked_needs_it()
    {
        Assert.Equal(["Size 5"], Lines(false, await App(needsNet10: true)));
        Assert.Equal(["Size 5"], Lines(true, await App()));
    }

    [Fact]
    public async Task Only_an_older_copy_for_everyone_needs_permission()
    {
        Assert.Equal(["Size 5", "Permission"], Lines(false, await App(forEveryone: "1.0.0")));
        Assert.Equal(["Size 5"], Lines(false, await App(forMe: "1.0.0")));
        Assert.Equal(["Size 5"], Lines(false, await App(forEveryone: "2.0.0", forMe: "1.0.0")));
    }

    [Fact]
    public async Task An_app_that_comes_as_a_package_needs_permission_when_it_is_new_too()
    {
        var app = new AppChoice(new KillerApp("Any", "any.deb", "text", IsPackage: true));
        await AppCheck.RunAsync([app], (_, _) => null, new GitHubReleases(new FakeGitHub(_ => new(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"tag_name":"v2.0.0","assets":[{"name":"any.deb","size":5242880}]}"""),
        })));

        Assert.True(app.ForEveryone);
        Assert.Equal(["Size 5", "Permission"], Lines(false, app));
    }

    [Theory]
    [InlineData(true, "8.0.34", "10.0.16")]
    [InlineData(false, "8.0.34", "9.0.23", "11.0.1")]
    [InlineData(false, "10.0.0-rc.2.25502.107")]
    [InlineData(false)]
    public void NET_10_is_there_only_as_a_finished_10_0(bool there, params string[] installed) =>
        Assert.Equal(there, DotNet.Has10(installed));
}
