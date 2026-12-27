using KillerSetup.Features.Wizard;
using Xunit;

namespace KillerSetup.Tests;

public class SetupFlowTests
{
    private static SetupFlow Flow()
    {
        AppChoice[] apps = [new(new("KillerPDF", "KillerPDF.exe", "pdf")), new(new("KillerNotes", "KillerNotes.exe", "notes"))];
        // Neither is installed and both have a release, so both can be ticked.
        foreach (var app in apps) app.Answered(new(new Version(2, 0, 1), "v2.0.1", null));
        return new(apps);
    }

    [Fact]
    public void It_opens_on_the_welcome_page_with_nowhere_to_go_back_to()
    {
        var flow = Flow();

        Assert.Equal(SetupPage.Welcome, flow.Page);
        Assert.False(flow.CanGoBack);
        Assert.True(flow.CanGoNext);
    }

    [Fact]
    public void Choosing_needs_at_least_one_app_and_keeps_the_ticks_on_the_way_back()
    {
        var flow = Flow();
        flow.Next();
        Assert.Equal(SetupPage.ChooseApps, flow.Page);
        Assert.False(flow.CanGoNext);
        flow.Next();
        Assert.Equal(SetupPage.ChooseApps, flow.Page);

        flow.Apps[1].IsChosen = true;
        Assert.True(flow.CanGoNext);

        flow.Back();
        Assert.Equal(SetupPage.Welcome, flow.Page);
        flow.Next();
        Assert.Equal(["KillerNotes"], flow.Chosen.Select(a => a.Name));
    }

    [Fact]
    public void Working_waits_for_the_work_and_Done_leaves_nothing_to_cancel()
    {
        var flow = Flow();
        flow.Apps[0].IsChosen = true;
        flow.Next();
        flow.Next();
        Assert.Equal(SetupPage.Working, flow.Page);
        Assert.False(flow.CanGoBack);
        Assert.False(flow.CanGoNext);
        Assert.True(flow.CanCancel);

        flow.WorkFinished();
        Assert.True(flow.CanGoNext);
        flow.Next();
        Assert.Equal(SetupPage.Done, flow.Page);
        Assert.False(flow.CanGoBack);
        Assert.False(flow.CanGoNext);
        Assert.False(flow.CanCancel);
    }
}
