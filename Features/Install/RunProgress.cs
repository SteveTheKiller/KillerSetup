namespace KillerSetup.Features.Install;

/// <summary>What a bar shows: how much of it is filled, from 0 to 1, that work is going on which nobody can measure, or that it stopped.</summary>
public readonly record struct RunBar(double Filled, bool IsBusy, bool HasStopped);

/// <summary>How far a run is. A download is measured in bytes. Checking and installing are not, so they are never a number.</summary>
public static class RunProgress
{
    /// <param name="said">The size the release names, for a server that doesn't say how much it sends.</param>
    public static RunBar Of(RunStep step, long? said = null)
    {
        double here = Share(step, said) ?? 0;
        return step.State switch
        {
            StepState.Done => new(1, false, false),
            StepState.Failed when step.Problem == Problem.NotNeeded => new(0, false, false),   // no fault
            StepState.Failed => new(here, false, true),
            StepState.Installing => new(0, true, false),
            StepState.Downloading => IsChecking(step, said) || Share(step, said) is null ? new(0, true, false) : new(here, false, false),
            StepState.Downloaded => new(1, false, false),
            _ => new(step.File is null ? here : 1, false, false),
        };
    }

    /// <summary>The file is here, and its checksum and signature are being looked at.</summary>
    public static bool IsChecking(RunStep step, long? said = null) => step.State == StepState.Downloading && Share(step, said) >= 1;

    /// <summary>The whole run, from 0 to 1. The download is the first half of each app.</summary>
    /// <param name="said">The size the release names for a step's app.</param>
    public static double Of(IReadOnlyCollection<RunStep> steps, Func<RunStep, long?>? said = null) => steps.Count == 0 ? 0 : steps.Average(step => step.State switch
    {
        StepState.Done or StepState.Failed => 1,
        StepState.Installing or StepState.Downloaded => 0.5,
        _ => (Share(step, said?.Invoke(step)) ?? 0) / 2,
    });

    private static double? Share(RunStep step, long? said) =>
        (step.Total ?? said) is { } all and > 0 ? Math.Min(1, (double)step.Bytes / all) : null;
}
