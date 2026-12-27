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
