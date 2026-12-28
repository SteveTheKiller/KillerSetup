using KillerSetup.Features.Catalog;
using KillerSetup.Features.Install;
using KillerSetup.Features.Wizard;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>The one option on the Choose apps page: whether new apps are for everyone on the computer.</summary>
public class ForEveryoneTests
{
    private static readonly Computer Usual = new(HasNet10: true, CanElevate: true);

    private static SetupFlow Flow(Computer computer, params AppChoice[] apps)
    {
        foreach (var app in apps) app.Answered(new(new Version(2, 0, 1), "v2.0.1", null, 5));
        return new(apps);
    }

    private static AppChoice App(string name, Computer computer, bool oneAccountOnly = false, bool package = false, params InstalledCopy[] copies)
    {
        var app = new AppChoice(new(name, name + ".exe", "text", OneAccountOnly: oneAccountOnly, IsPackage: package));
        app.Found(copies, computer);
        return app;
    }

    [Fact]
    public void New_apps_are_for_this_account_until_the_user_asks_for_everyone()
    {
        var flow = Flow(Usual, App("New", Usual), App("Mine", Usual, copies: new InstalledCopy(new(2, 0, 0), AllUsers: false)));
        flow.TickAllOrNone();
        Assert.True(flow.OffersEveryone);
        Assert.False(InstallPlan.For(flow.Chosen, Usual).NeedsPermission);

        flow.ForEveryone = true;

        // An update keeps the kind of copy that is there.
        Assert.Equal([("New", true), ("Mine", false)], InstallPlan.For(flow.Chosen, Usual).Apps.Select(job => (job.App.Name, job.Everyone)));
        Assert.Contains(BoxFacts.For([.. flow.Chosen], net10Missing: false), fact => fact.Key == "Permission");

        flow.ForEveryone = false;
        Assert.False(InstallPlan.For(flow.Chosen, Usual).NeedsPermission);
    }

    [Fact]
    public void It_is_offered_only_while_every_ticked_new_app_can_do_it()
    {
        AppChoice first = App("New", Usual), one = App("KillerMCP", Usual, oneAccountOnly: true);
        var flow = Flow(Usual, first, one);
        first.IsChosen = true;
        flow.ForEveryone = true;
        Assert.True(first.ForEveryone);

        one.IsChosen = true;
        Assert.Equal("KillerMCP", flow.KeepsFromEveryone?.Name);
        Assert.False(flow.ForEveryone);
        Assert.False(first.ForEveryone);

        // The wish stands, and holds again once nothing is in its way.
        one.IsChosen = false;
        Assert.Null(flow.KeepsFromEveryone);
        Assert.True(flow.ForEveryone);
        Assert.True(first.ForEveryone);
    }

    private static readonly InstalledCopy Mine = new(new(2, 0, 0), AllUsers: false), Ours = new(new(2, 0, 0), AllUsers: true);

    /// <summary>Started as administrator with no way to restart without the rights. Every installer would work for everyone.</summary>
    [Fact]
    public void A_KillerSetup_that_runs_as_administrator_offers_only_what_it_can_do()
    {
        var elevated = Usual with { IsElevated = true };
        AppChoice added = App("New", elevated), mine = App("Mine", elevated, copies: Mine), ours = App("Ours", elevated, copies: Ours),
            twice = App("Twice", elevated, copies: [Ours, Mine]), one = App("KillerMCP", elevated, oneAccountOnly: true);
        var flow = Flow(elevated, added, mine, ours, twice, one);

        // A new app is refused there too, because the part with the rights can't tell who said yes to this window.
        Assert.Equal([AppState.RunsAsAdministrator, AppState.RunsAsAdministrator, AppState.Update, AppState.Twice, AppState.RunsAsAdministrator], flow.Apps.Select(app => app.State));
        Assert.False(added.CanChoose);
        Assert.False(flow.OffersEveryone);
        Assert.False(mine.IsChosen);
        Assert.True(ours.IsChosen);
        Assert.False(twice.CanKeepOne);
    }

    /// <summary>UAC is off, or this is the built-in Administrator.</summary>
    [Fact]
    public void Where_every_program_has_the_rights_a_copy_for_one_account_cannot_be_updated()
    {
        var always = Usual with { IsElevated = true, AlwaysAdministrator = true };
        AppChoice mine = App("Mine", always, copies: Mine), twice = App("Twice", always, copies: [Ours, Mine]), one = App("KillerMCP", always, oneAccountOnly: true);
        Flow(always, mine, twice, one);

        Assert.Equal(AppState.RunsAsAdministrator, mine.State);
        Assert.True(one.CanChoose);
        Assert.True(twice.CanKeepOne);
    }

    /// <summary>A standard account started it with an administrator's password. With the built-in Administrator's, Windows
    /// never asks, and work for one account would go to that Administrator and not to the person at the screen.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Started_with_another_persons_password_it_leaves_every_single_account_alone(bool builtInAdministrator)
    {
        var someoneElses = Usual with { IsElevated = true, AlwaysAdministrator = builtInAdministrator, ForSomeoneElse = true };
        AppChoice one = App("KillerMCP", someoneElses, oneAccountOnly: true), mcp = App("KillerMCP", someoneElses, oneAccountOnly: true, copies: Mine),
            mine = App("Mine", someoneElses, copies: Mine), twice = App("Twice", someoneElses, copies: [Ours, Mine]), ours = App("Ours", someoneElses, copies: Ours);
        Flow(someoneElses, one, mcp, mine, twice, ours);

        Assert.All([one, mcp, mine], app => Assert.Equal(AppState.RunsAsAdministrator, app.State));
        Assert.Equal(AppState.Twice, twice.State);
        Assert.False(twice.CanKeepOne);
        Assert.True(ours.IsChosen);
    }

    [Theory]
    [InlineData(true, 1, true)]    // Windows never asks
    [InlineData(true, 2, false)]   // this window was started as administrator, and anyone may have said yes to that
    [InlineData(false, 3, true)]   // it will ask
    [InlineData(false, 1, false)]  // a standard account
    public void Only_an_administrators_window_may_add_apps_for_everyone(bool elevated, int type, bool may) =>
        Assert.Equal(may, KillerSetup.Services.AccountRights.IsAdministrators((elevated, type)));

    [Fact]
    public void An_update_of_an_app_for_one_account_is_not_in_the_way()
    {
        var flow = Flow(Usual, App("New", Usual), App("KillerMCP", Usual, oneAccountOnly: true, copies: new InstalledCopy(new(2, 0, 0), AllUsers: false)));
        flow.TickAllOrNone();
        flow.ForEveryone = true;

        Assert.Null(flow.KeepsFromEveryone);
        Assert.True(flow.ForEveryone);
    }

    [Fact]
    public void There_is_nothing_to_choose_where_only_one_kind_is_possible()
    {
        Computer limited = Usual with { CanElevate = false }, always = Usual with { AlwaysAdministrator = true };

        Assert.False(Flow(limited, App("New", limited)).OffersEveryone);
        Assert.False(Flow(always, App("New", always)).OffersEveryone);
        Assert.False(Flow(Usual, App("Package", Usual, package: true)).OffersEveryone);
        Assert.False(Flow(Usual, App("KillerMCP", Usual, oneAccountOnly: true)).OffersEveryone);
        Assert.False(Flow(Usual, App("Mine", Usual, copies: new InstalledCopy(new(2, 0, 0), AllUsers: false))).OffersEveryone);
    }
}
