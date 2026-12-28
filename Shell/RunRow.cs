using System.ComponentModel;
using KillerSetup.Features.Install;
using KillerSetup.Services;

namespace KillerSetup.Shell;

/// <summary>One line of the Working and Done pages: an app or .NET 10, and in words how far it is.</summary>
/// <param name="size">The installer's size in bytes, when GitHub named it.</param>
public sealed class RunRow : INotifyPropertyChanged
{
    private readonly RunStep _step;
    private readonly long? _size;

    public RunRow(RunStep step, long? size)
    {
        (_step, _size) = (step, size);
        Text = Words();
        // The bytes come from a download's own thread. A binding takes that.
        step.PropertyChanged += (_, _) => Say();
    }

    /// <summary>The app, for its picture and wordmark. Empty for .NET 10, whose row has the .NET logo.</summary>
    public string App => _step.Job?.App.Name ?? "";
    /// <summary>Marked, or the dot of .NET 10 would stand behind the 10 in Arabic.</summary>
    public string Name => BidiText.LeftToRight(_step.Name)!;
    public string Text { get; private set; }
    public bool IsOpen => _step.State == StepState.AppOpen;
    public bool CanAsk => !_step.OnlyByHand;
    public bool IsDone => _step.State == StepState.Done;
    public bool HasFailed => _step is { State: StepState.Failed, Problem: not Problem.NotNeeded };

    // What the row's bar shows.
    private RunBar _bar;
    public double Filled => _bar.Filled;
    public bool IsBusy => _bar.IsBusy;
    public bool HasStopped => _bar.HasStopped;

    /// <summary>Says it again, for a new language too.</summary>
    internal void Say()
    {
        string text = Words();
        var bar = RunProgress.Of(_step, _size);
        // While it downloads, a screen reader hears the words only when they are new ones, and the bar moves on its own.
        bool same = text == Text && _step.State == StepState.Downloading;
        bool moved = bar != _bar;
        (Text, _bar) = (text, bar);
        if (!same) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        else if (moved) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Filled)));
    }

    private string Words() => _step switch
    {
        { State: StepState.Failed, Problem: { } problem } => string.Format(LocaleManager.Loc("Str_Problem_" + problem), _step.SavedSettings),
        { State: StepState.Downloading } when RunProgress.IsChecking(_step, _size) => LocaleManager.Loc("Str_Run_Checking"),
        { State: StepState.Downloading } => (_step.Total ?? _size) is { } all
            ? string.Format(LocaleManager.Loc("Str_Run_DownloadingOf"), Megabytes(Math.Min(_step.Bytes, all)), Megabytes(all))
            : string.Format(LocaleManager.Loc("Str_Run_Downloading"), Megabytes(_step.Bytes)),
        { State: StepState.Done, Job: { } job } => string.Format(LocaleManager.Loc(_step switch
        {
            { NotConnected: true } => "Str_Run_DoneNotConnected",
            { OldOneRuns: true } => "Str_Run_DoneOldRuns",
            _ => "Str_Run_DoneVersion",
        }), (_step.Found ?? job.Version).ToString(3)),
        { State: StepState.AppOpen, OnlyByHand: true } => LocaleManager.Loc("Str_Run_OnlyByHand"),
        _ => LocaleManager.Loc("Str_Run_" + _step.State),
    };

    private static long Megabytes(long bytes) => (long)Math.Round(bytes / (1024.0 * 1024));

    public event PropertyChangedEventHandler? PropertyChanged;
}
