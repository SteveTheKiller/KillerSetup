using System.ComponentModel;
using KillerSetup.Features.Catalog;

namespace KillerSetup.Features.Install;

/// <summary>A file that was fetched and checked.</summary>
public sealed record ReadyFile(string Path, string Sha256, Version Version);

/// <summary>What a run does to the computer. A null job is .NET 10.</summary>
public interface IInstallWork
{
    bool HasNet10 { get; }
    string? DisplayVersion(string app, bool everyone);
    Task<ReadyFile> DownloadAsync(AppJob? job, Action<long> progress, CancellationToken cancel);

    /// <summary>Installs for this account, with its normal rights, and gives the installer's exit code.</summary>
    Task<int> InstallAsync(AppJob job, ReadyFile file);

    /// <summary>Lets Windows ask, once. Throws NoPermission when the answer is no.</summary>
    Task<IElevatedWork> AskPermissionAsync();

    bool IsOpen(AppJob job);
    void AskToClose(AppJob job);

    /// <summary>A moment before looking again whether the app is still open.</summary>
    Task PauseAsync(CancellationToken cancel);
}

/// <summary>The part of a run with administrator rights. They end when it is disposed.</summary>
public interface IElevatedWork : IDisposable
{
    Task<int> InstallAsync(AppJob? job, ReadyFile file);
}

public enum StepState { Waiting, Downloading, Downloaded, AppOpen, Installing, Done, Failed }

/// <summary>One line of the Working page: .NET 10 or an app.</summary>
public sealed class RunStep(AppJob? job) : INotifyPropertyChanged
{
    public AppJob? Job { get; } = job;
    public string Name => Job?.App.Name ?? ".NET 10";
    public StepState State { get; private set; }
    public Problem? Problem { get; private set; }
    /// <summary>How much of the download is here.</summary>
    public long Bytes { get; private set; }
    public bool IsOver => State is StepState.Done or StepState.Failed;

    internal ReadyFile? File { get; set; }

    internal void Is(StepState state, Problem? problem = null)
    {
        (State, Problem) = (state, problem);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    internal void Has(long bytes)
    {
        Bytes = bytes;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Bytes)));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>
/// Carries a plan out. Everything is fetched and checked first, so nothing is changed when a download fails. Then come
/// the parts Windows asks about, with one question, and then the apps for this account. What goes wrong with one app
/// ends that app only, and every step ends as done or with the reason.
/// </summary>
public sealed class InstallRun
{
    private readonly IInstallWork _work;
    private readonly CancellationTokenSource _stop = new();
    private RunStep? _open;
    private bool _skip;
    private int? _patience;

    /// <summary>How long an app gets to close after the question: ten seconds. Then its installer goes ahead if it can.</summary>
    private const int PausesToClose = 20;

    public InstallRun(InstallPlan plan, IInstallWork work)
    {
        _work = work;
        Steps = [.. plan.Net10 ? [new RunStep(null)] : Array.Empty<RunStep>(), .. plan.Apps.Select(job => new RunStep(job))];
    }

    public IReadOnlyList<RunStep> Steps { get; }

    /// <summary>The apps that are done, in the order they finished.</summary>
    public IReadOnlyList<KillerApp> Installed => _installed;
    private readonly List<KillerApp> _installed = [];

    private void Finish(RunStep step)
    {
        if (step.Job is { } job) _installed.Add(job.App);
        step.Is(StepState.Done);
    }

    /// <summary>.NET 10 is installed, and Windows wants a restart to finish it.</summary>
    public bool NeedsRestart { get; private set; }

    /// <summary>Ends the downloads at once. An installer that is running finishes, and no other starts.</summary>
    public void Stop() => _stop.Cancel();

    /// <summary>Asks the open app that the run waits for to close. It can still ask about unsaved work.</summary>
    public void AskToClose()
    {
        if (_open is not { } step) return;
        _patience ??= PausesToClose;
        _work.AskToClose(step.Job!);
    }

    /// <summary>Leaves out the open app that the run waits for.</summary>
    public void Skip() => _skip = _open is not null;

    public async Task RunAsync()
    {
        foreach (var step in Steps) await DownloadAsync(step);

        var elevated = Steps.Where(step => !step.IsOver && step.Job is not { Everyone: false }).ToList();
        if (elevated.Count > 0 && !_stop.IsCancellationRequested)
        {
            try
            {
                using var permission = await _work.AskPermissionAsync();
                foreach (var step in elevated) await InstallAsync(step, permission);
            }
            catch (Exception error) { foreach (var step in elevated.Where(step => !step.IsOver)) step.Is(StepState.Failed, Why(error)); }
        }
        foreach (var step in Steps.Where(step => !step.IsOver)) await InstallAsync(step, null);
    }

    /// <summary>It needs .NET 10, which is neither there nor still to come in this run.</summary>
    private bool LacksNet10(RunStep step) => step.Job is { App.NeedsNet10: true } && !_work.HasNet10
        && !Steps.Any(other => other.Job is null && other.State != StepState.Failed);

    private async Task DownloadAsync(RunStep step)
    {
        if (_stop.IsCancellationRequested) { step.Is(StepState.Failed, Problem.Stopped); return; }
        if (LacksNet10(step)) { step.Is(StepState.Failed, Problem.NoNet10); return; }
        step.Is(StepState.Downloading);
        try
        {
            step.File = await _work.DownloadAsync(step.Job, step.Has, _stop.Token);
            step.Is(StepState.Downloaded);
        }
        catch (Exception error) { step.Is(StepState.Failed, Why(error)); }
    }

    /// <summary>Any error ends only the step it happened in, also one that nobody expected.</summary>
    private static Problem Why(Exception error) => error switch
    {
        OperationCanceledException => Problem.Stopped,
        InstallException known => known.Problem,
        _ => Problem.Failed,
    };

    private async Task InstallAsync(RunStep step, IElevatedWork? permission)
    {
        try
        {
            if (LacksNet10(step)) { step.Is(StepState.Failed, Problem.NoNet10); return; }
            if (step.Job is { } job)
            {
                await WaitUntilClosedAsync(step);
                // Something else may have installed or removed a copy since the choice was made.
                var copies = InstalledCopies.Find(job.App.Name, _work.DisplayVersion);
                if (copies.Count > 1 || copies.Any(copy => copy.AllUsers != job.Everyone) || job.Everyone && copies.Count == 0 && !job.IsNew)
                    throw new InstallException(Problem.Failed);
                if (copies.Any(copy => copy.Version >= job.Version)) { Finish(step); return; }
            }
            _stop.Token.ThrowIfCancellationRequested();
            step.Is(StepState.Installing);
            int code = permission is not null ? await permission.InstallAsync(step.Job, step.File!) : await _work.InstallAsync(step.Job!, step.File!);
            if (IsThere(step)) NeedsRestart |= step.Job is null && code is 1641 or 3010;
            else throw new InstallException(Reason(code));
            Finish(step);
        }
        catch (Exception error) { step.Is(StepState.Failed, Why(error)); }
    }

    /// <summary>An exit code is only a claim, so Windows' own list decides.</summary>
    private bool IsThere(RunStep step) => step.Job is not { } job ? _work.HasNet10
        : InstalledCopies.Find(job.App.Name, _work.DisplayVersion).Any(copy => copy.AllUsers == job.Everyone && copy.Version >= job.Version);

    private async Task WaitUntilClosedAsync(RunStep step)
    {
        (_open, _skip, _patience) = (step, false, null);
        try
        {
            while (_work.IsOpen(step.Job!))
            {
                if (_patience-- <= 0 && step.Job!.App.UpdatesWhileOpen) return;
                if (step.State != StepState.AppOpen) step.Is(StepState.AppOpen);
                await _work.PauseAsync(_stop.Token);
                if (_skip) throw new InstallException(Problem.AppOpen);
            }
        }
        finally { _open = null; }
    }

    /// <summary>The exit codes the apps' installers share, and Windows Installer's.</summary>
    private static Problem Reason(int code) => code switch
    {
        10 => Problem.NoNet10,
        112 => Problem.DiskFull,
        1618 => Problem.Busy,
        1625 => Problem.NotVerified,
        _ => Problem.Failed,
    };
}
