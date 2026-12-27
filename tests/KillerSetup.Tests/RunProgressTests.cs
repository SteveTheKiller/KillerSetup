using KillerSetup.Features.Catalog;
using KillerSetup.Features.Install;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>What the bar of a row and the bar of the whole run show.</summary>
public class RunProgressTests
{
    private static RunStep Step(string app = "KillerNotes") =>
        new(new AppJob(new KillerApp(app, app + ".exe", "text"), new Version(2, 0, 1), "v2.0.1", Everyone: false));

    private static RunStep At(StepState state, long bytes = 0, long? of = null, Problem? problem = null)
    {
        var step = Step();
        step.Has(bytes, of);
        step.Is(state, problem);
        return step;
    }

    [Fact]
    public void A_download_fills_the_bar_by_its_real_bytes()
    {
        Assert.Equal(new RunBar(0.25, false, false), RunProgress.Of(At(StepState.Downloading, 5, 20)));
        Assert.Equal(new RunBar(0.5, false, false), RunProgress.Of(At(StepState.Downloading, 5), said: 10));
    }

    [Fact]
    public void Without_a_size_it_is_busy_and_makes_no_percentage_up() =>
        Assert.Equal(new RunBar(0, true, false), RunProgress.Of(At(StepState.Downloading, 5)));

    [Fact]
    public void Checking_and_installing_have_no_measure_so_the_bar_is_busy()
    {
        Assert.True(RunProgress.Of(At(StepState.Downloading, 20, 20)).IsBusy);
        Assert.True(RunProgress.Of(At(StepState.Installing, 20, 20)).IsBusy);
    }

    [Theory]
    [InlineData(StepState.Downloading, 19, false)]
    [InlineData(StepState.Downloading, 20, true)]
    [InlineData(StepState.Installing, 20, false)]
    public void A_whole_download_is_being_checked(StepState state, long bytes, bool checking) =>
        Assert.Equal(checking, RunProgress.IsChecking(At(state, bytes, 20)));

    [Fact]
    public void An_app_that_waits_is_still()
    {
        Assert.Equal(new RunBar(0, false, false), RunProgress.Of(At(StepState.Waiting)));
        Assert.Equal(new RunBar(1, false, false), RunProgress.Of(At(StepState.Downloaded, 20, 20)));
        Assert.Equal(new RunBar(1, false, false), RunProgress.Of(At(StepState.AppOpen, 20, 20)));
        // A package that nothing was downloaded for.
        Assert.Equal(new RunBar(0, false, false), RunProgress.Of(At(StepState.AppOpen)));
    }

    [Fact]
    public void Done_is_full_and_a_failure_stops_where_it_was()
    {
        Assert.Equal(new RunBar(1, false, false), RunProgress.Of(At(StepState.Done)));
        Assert.Equal(new RunBar(0.25, false, true), RunProgress.Of(At(StepState.Failed, 5, 20, Problem.Download)));
    }

    [Fact]
    public void The_run_counts_a_download_as_half_of_its_app_and_ends_full_whatever_happened()
    {
        Assert.Equal(0, RunProgress.Of([Step(), Step()]));
        Assert.Equal(0.25, RunProgress.Of([At(StepState.Downloading, 10, 20), Step()]) * 2, 3);
        Assert.Equal(0.5, RunProgress.Of([At(StepState.Installing), At(StepState.Downloaded, 20, 20)]), 3);
        Assert.Equal(1, RunProgress.Of([At(StepState.Done), At(StepState.Failed, 5, 20, Problem.Download)]), 3);
        Assert.Equal(0, RunProgress.Of([]));
    }
}
