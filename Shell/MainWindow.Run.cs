using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using KillerSetup.Features.Install;
using KillerSetup.Features.Wizard;
using KillerSetup.Services;

namespace KillerSetup.Shell;

// The Working and Done pages. They are one page with the same rows. What happens in which order is InstallRun's.
public partial class MainWindow
{
    /// <summary>What a run does to the computer. Tests put a computer of their own in its place.</summary>
    internal static Func<IInstallWork> Work { get; set; } = HostComputer.Work;

    private InstallRun? _run;
    private bool _stopping, _closeAfterRun;

    private bool IsRunning => _run is not null && _flow.Page == SetupPage.Working;

    private async void StartRun()
    {
        var plan = InstallPlan.For(_flow.Chosen, ThisComputer());
        var work = Work();
        _run = new InstallRun(plan, work);
        long? Said(RunStep step) => _flow.Apps.FirstOrDefault(app => app.App == step.Job?.App)?.Size;
        RunList.ItemsSource = _run.Steps.Select(step => new RunRow(step, Said(step))).ToList();
        foreach (var step in _run.Steps)
            step.PropertyChanged += (_, change) =>
            {
                if (change.PropertyName != nameof(RunStep.Bytes)) ShowPage();
                // The bytes come from a download's own thread.
                Dispatcher.BeginInvoke(new Action(() => TotalBar.Filled = RunProgress.Of(_run.Steps, Said)));
            };
        ShowPage();
        try { await _run.RunAsync(); }
        finally { (work as IDisposable)?.Dispose(); }
        _flow.WorkFinished();
        _flow.Next();
        if (_closeAfterRun) { Close(); return; }
        ShowPage();
        Activate();
    }

    private void ShowRun()
    {
        if (_run is not { } run) return;
        bool done = _flow.Page == SetupPage.Done;
        TotalBar.Visibility = done ? Visibility.Collapsed : Visibility.Visible;
        RunTitle.SetResourceReference(TextBlock.TextProperty, done ? "Str_Done_Title" : "Str_Working_Title");
        RunText.Text = done ? Outcome(run) : Announcement(run);
        foreach (RunRow row in RunList.ItemsSource!) row.Say();
        // An app goes in the box when it is installed.
        Box.Show([.. run.Installed.Select(app => _flow.Apps.First(choice => choice.App == app))], canTick: false, facts: false);
    }

    /// <summary>Before Windows asks: what it will ask for. Where it never asks: why the apps are for everyone.</summary>
    private static string Announcement(InstallRun run)
    {
        if (run.Steps.All(step => step.Job is { NeedsPermission: false })) return LocaleManager.Loc("Str_Working_Text");
        string shared = string.Join(", ", run.Steps.Where(step => step.Job is not { NeedsPermission: false }).Select(step => BidiText.LeftToRight(step.Name)));
        return LocaleManager.Loc("Str_Working_Text") + " " + string.Format(LocaleManager.Loc(NeverAsks() ? "Str_Working_NeverAsks" : IsElevated() ? "Str_Working_AsAdministrator" : "Str_Working_Permission"), shared);
    }

    private static string Outcome(InstallRun run)
    {
        int done = run.Steps.Count(step => step.State == StepState.Done);
        string text = LocaleManager.Loc(done == run.Steps.Count ? "Str_Done_All" : done > 0 || run.Steps.Any(step => step.Updated) ? "Str_Done_Some" : "Str_Done_None");
        return run.NeedsRestart ? text + " " + LocaleManager.Loc("Str_Done_Restart") : text;
    }

    private void AskToClose_Click(object sender, RoutedEventArgs e) => _run?.AskToClose();
    private void SkipApp_Click(object sender, RoutedEventArgs e) => _run?.Skip();

    /// <summary>Ends the downloads. An installer that is running always finishes.</summary>
    private void StopRun()
    {
        _stopping = true;
        _run!.Stop();
        ShowPage();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel || !IsRunning) return;
        // The window goes when the run has ended, which takes a moment at most unless an installer is at work.
        e.Cancel = _closeAfterRun = true;
        StopRun();
    }
}
