using System.Net;
using KillerSetup.Features.Catalog;
using KillerSetup.Features.Install;
using KillerSetup.Features.Wizard;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>What can be ticked on this computer, and what a run then does.</summary>
public class InstallPlanTests
{
    private static readonly Computer Usual = new(HasNet10: true, CanElevate: true);

    private static async Task<AppChoice> App(string name, Computer computer, string? everyone = null, string? me = null, bool net10 = false)
    {
        var app = new AppChoice(new KillerApp(name, name + ".exe", "text", net10));
        var gitHub = new FakeGitHub(_ => new(HttpStatusCode.OK)
        {
            Content = new StringContent($$"""{"tag_name":"v2.0.1","assets":[{"name":"{{name}}.exe","size":5}]}"""),
        });
        await AppCheck.RunAsync([app], (_, all) => all ? everyone : me, new GitHubReleases(gitHub), computer);
        return app;
    }

    [Fact]
    public async Task An_update_keeps_the_kind_of_copy_that_is_there_and_a_new_app_is_for_this_account()
    {
        AppChoice[] apps = [await App("New", Usual), await App("Mine", Usual, me: "2.0.0"), await App("Ours", Usual, everyone: "2.0.0")];

        var plan = InstallPlan.For(apps, Usual);

        Assert.Equal([("Ours", true), ("New", false), ("Mine", false)], plan.Apps.Select(job => (job.App.Name, job.Everyone)));
        Assert.All(plan.Apps, job => Assert.Equal((new Version(2, 0, 1), "v2.0.1"), (job.Version, job.Tag)));
        Assert.True(plan.NeedsPermission);
    }

    /// <summary>UAC is off there, or it is the built-in Administrator. An installer then always installs for everyone.</summary>
    [Fact]
    public async Task Where_Windows_never_asks_a_new_app_is_for_everyone_and_an_update_still_keeps_its_kind()
    {
        var always = Usual with { AlwaysAdministrator = true };
        AppChoice[] apps = [await App("New", always), await App("Mine", always, me: "2.0.0"), await App("Ours", always, everyone: "2.0.0")];

        var plan = InstallPlan.For(apps, always);

        Assert.Equal([("New", true, true), ("Ours", true, false), ("Mine", false, false)], plan.Apps.Select(job => (job.App.Name, job.Everyone, job.IsNew)));
        Assert.DoesNotContain(BoxFacts.For(apps, net10Missing: true, neverAsks: true), fact => fact.Key == "Permission");
    }

    [Fact]
    public async Task Only_work_for_this_account_asks_for_no_permission()
    {
        var plan = InstallPlan.For([await App("New", Usual, net10: true), await App("Mine", Usual, me: "2.0.0")], Usual);

        Assert.False(plan.Net10);
        Assert.False(plan.NeedsPermission);
    }

    [Fact]
    public async Task Missing_Net10_comes_along_only_with_an_app_that_needs_it()
    {
        var bare = Usual with { HasNet10 = false };

        Assert.False(InstallPlan.For([await App("Plain", bare)], bare).Net10);
        var plan = InstallPlan.For([await App("Needs", bare, net10: true)], bare);
        Assert.True(plan.Net10);
        Assert.True(plan.NeedsPermission);
    }

    [Fact]
    public async Task An_app_that_is_there_twice_says_so_and_is_never_updated_by_itself()
    {
        var app = await App("Both", Usual, everyone: "2.0.0", me: "1.9.0");

        Assert.Equal(AppState.Twice, app.State);
        Assert.False(app.CanChoose);
        Assert.False(app.IsChosen);
    }

    [Theory]
    [InlineData("2.0.0", "1.9.0", false)]
    [InlineData("2.0.0", "2.0.1", false)]
    [InlineData("2.0.1", "2.0.0", true)]
    public async Task Asked_to_an_app_that_is_there_twice_keeps_the_copy_for_everyone(string everyone, string me, bool isCurrent)
    {
        var app = await App("Both", Usual, everyone, me);
        Assert.True(app.CanKeepOne);

        app.KeepOne();

        Assert.Equal(AppState.KeepOne, app.State);
        Assert.True(app.IsChosen);
        var plan = InstallPlan.For([app], Usual);
        var job = Assert.Single(plan.Apps);
        Assert.Equal((true, true, isCurrent), (job.Everyone, job.KeepsOne, job.IsCurrent));
        Assert.Equal(!isCurrent, plan.NeedsPermission);
        Assert.Equal(isCurrent ? [] : ["Size", "Permission"], BoxFacts.For([app], net10Missing: false).Select(fact => fact.Key));

        app.IsChosen = false;
        Assert.Equal(AppState.Twice, app.State);
        Assert.False(app.CanChoose);
        Assert.True(app.CanKeepOne);
    }

    [Fact]
    public async Task Keeping_one_is_offered_only_when_this_account_can_do_all_of_it()
    {
        var limited = Usual with { CanElevate = false };

        Assert.False((await App("Old", limited, everyone: "2.0.0", me: "2.0.0")).CanKeepOne);
        Assert.True((await App("Current", limited, everyone: "2.0.1", me: "2.0.0")).CanKeepOne);
        Assert.False((await App("Needs", limited with { HasNet10 = false }, everyone: "2.0.1", me: "2.0.0", net10: true)).CanKeepOne);
        Assert.False((await App("Once", Usual, me: "2.0.0")).CanKeepOne);
    }

    /// <summary>KillerMCP's setup installs for one account, whatever rights it has.</summary>
    [Fact]
    public async Task An_app_that_is_only_ever_for_one_account_stays_that_where_Windows_never_asks()
    {
        var always = Usual with { AlwaysAdministrator = true };
        var app = new AppChoice(KillerApps.All.Single(app => app.Name == "KillerMCP"));
        await AppCheck.RunAsync([app], (_, _) => null, new GitHubReleases(new FakeGitHub(_ => new(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"tag_name":"v2.0.1","assets":[{"name":"KillerMCP-Setup.exe","size":5}]}"""),
        })), always);

        Assert.False(app.ForEveryone);
    }

    [Fact]
    public async Task Without_administrator_rights_an_app_for_everyone_is_left_alone()
    {
        var limited = Usual with { CanElevate = false };
        AppChoice ours = await App("Ours", limited, everyone: "2.0.0"), current = await App("Current", limited, everyone: "2.0.1"),
            mine = await App("Mine", limited, me: "2.0.0");

        Assert.Equal(AppState.UpdateNeedsAdmin, ours.State);
        Assert.False(ours.CanChoose);
        Assert.Equal(AppState.Current, current.State);
        Assert.True(mine.IsChosen);
    }

    [Fact]
    public async Task Without_administrator_rights_and_Net10_an_app_that_needs_it_stays_but_cannot_be_ticked()
    {
        var limited = new Computer(HasNet10: false, CanElevate: false);

        Assert.Equal(AppState.NewNeedsAdmin, (await App("New", limited, net10: true)).State);
        Assert.Equal(AppState.UpdateNeedsAdmin, (await App("Mine", limited, me: "2.0.0", net10: true)).State);
        Assert.True((await App("Plain", limited)).CanChoose);
    }
}
