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
    /// <param name="progress">Gets the bytes that are here, and how many there will be when the server says so.</param>
    Task<ReadyFile> DownloadAsync(AppJob? job, Action<long, long?> progress, CancellationToken cancel);

    /// <summary>Installs for this account, with its normal rights, and gives the installer's exit code.</summary>
    Task<int> InstallAsync(AppJob job, ReadyFile file);

    /// <summary>What an app that is in still needs in the user's own account. Gives false when that didn't work.</summary>
    Task<bool> FinishAsync(AppJob job);

    /// <summary>Lets Windows ask, once. Throws NoPermission when the answer is no.</summary>
    Task<IElevatedWork> AskPermissionAsync();

    /// <summary>Saves the app's settings in a file, before a copy of it is removed. Throws when it can't.</summary>
    ISavedSettings SaveSettings(AppJob job);

    /// <summary>Runs the uninstaller of this account's copy, waits until it is through, and gives its exit code.</summary>
    Task<int> RemoveAccountCopyAsync(AppJob job);

    /// <summary>The running programs of the installed copy, by their process ids.</summary>
    IReadOnlyCollection<int> OpenPrograms(AppJob job);

    /// <summary>Gives false when one of them can't be asked, so only the user can close it.</summary>
    bool AskToClose(AppJob job);

    /// <summary>A moment before looking again whether the app is still open.</summary>
    Task PauseAsync(CancellationToken cancel);
}

/// <summary>The part of a run with administrator rights. They end when it is disposed.</summary>
public interface IElevatedWork : IDisposable
{
    Task<int> InstallAsync(AppJob? job, ReadyFile file);
}

public interface ISavedSettings
{
    /// <summary>Puts back what is missing and reads all of it again. Gives null when it is all there, and otherwise the
    /// file, which then stays. It never throws.</summary>
    string? PutBack();
}

public enum StepState{ Waiting, Downloading, Downloaded, AppOpen, Installing, Done, Failed }

/// <summary>One line of the Working page: .NET 10 or an app.</summary>
public sealed class RunStep(AppJob? job) : INotifyPropertyChanged
{
    public AppJob? Job { get; } = job;
    public string Name => Job?.App.Name ?? ".NET 10";
    public StepState State { get; private set; }
    public Problem? Problem { get; private set; }
    /// <summary>How much of the download is here.</summary>
    public long Bytes { get; private set; }
    /// <summary>How much it will be, once the server has said it.</summary>
    public long? Total { get; private set; }
    public bool IsOver => State is StepState.Done or StepState.Failed;

    /// <summary>The file with the app's settings, when they could not be put back.</summary>
    public string? SavedSettings { get; internal set; }

    /// <summary>The app is open and couldn't be asked to close.</summary>
    public bool OnlyByHand { get; internal set; }

    /// <summary>The app is updated, and the version before it still runs.</summary>
    public bool OldOneRuns { get; internal set; }

    /// <summary>KillerMCP is in, and the AI apps of this account couldn't be connected to it.</summary>
    public bool NotConnected { get; internal set; }

    internal ReadyFile? File { get; set; }

    internal void Is(StepState state, Problem? problem = null)
    {
        (State, Problem) = (state, problem);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    internal void Has(long bytes, long? of = null)
    {
        (Bytes, Total) = (bytes, of);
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
        if (_work.AskToClose(step.Job!)) return;
        step.OnlyByHand = true;
        step.Is(step.State);
    }

    /// <summary>Leaves out the open app that the run waits for.</summary>
    public void Skip() => _skip = _open is not null;

    public async Task RunAsync()
    {
        foreach (var step in Steps) await DownloadAsync(step);

        var elevated = Steps.Where(step => !step.IsOver && step.Job is not { NeedsPermission: false }).ToList();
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
        // A package manager fetches and checks its packages itself.
        if (step.Job is { IsCurrent: true } or { App.IsPackage: true }) return;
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
                if (!job.KeepsOne && copies.Any(copy => copy.AllUsers != job.Everyone) || job.Everyone && !job.IsNew && !copies.Any(copy => copy.AllUsers))
                    throw new InstallException(Problem.Failed);
                if (job.KeepsOne)
                {
                    _stop.Token.ThrowIfCancellationRequested();
                    await KeepOneAsync(step, permission);
                    if (step.SavedSettings is not null) throw new InstallException(Problem.SettingsSaved);
                    Finish(step);
                    return;
                }
                if (copies.Any(copy => copy.Version >= job.Version)) { Finish(step); return; }
            }
            _stop.Token.ThrowIfCancellationRequested();
            step.Is(StepState.Installing);
            var before = step.Job is { } open ? _work.OpenPrograms(open) : [];
            await RunInstallerAsync(step, permission);
            // An installer may have started the app again, and that one is new.
            step.OldOneRuns = before.Count > 0 && _work.OpenPrograms(step.Job!).Intersect(before).Any();
            if (step.Job is { } added) step.NotConnected = !await _work.FinishAsync(added);
            Finish(step);
        }
        catch (Exception error) { step.Is(StepState.Failed, step.SavedSettings is null ? Why(error) : Problem.SettingsSaved); }
    }

    private async Task RunInstallerAsync(RunStep step, IElevatedWork? permission)
    {
        int code = permission is not null ? await permission.InstallAsync(step.Job, step.File!) : await _work.InstallAsync(step.Job!, step.File!);
        if (!IsThere(step)) throw new InstallException(Reason(code));
        NeedsRestart |= step.Job is null && code is 1641 or 3010;
    }

    /// <summary>Two copies share the account's settings, and some uninstallers delete them. So they are saved first and put
    /// back last, whatever happens in between. This account's copy goes only when the one for everyone is up to date.</summary>
    private async Task KeepOneAsync(RunStep step, IElevatedWork? permission)
    {
        var job = step.Job!;
        step.Is(StepState.Installing);
        var settings = _work.SaveSettings(job);
        try
        {
            if (!IsThere(step))
                if (permission is null) throw new InstallException(Problem.Failed);
                else await RunInstallerAsync(step, permission);
            // Several installers for everyone have removed it by now.
            if (_work.DisplayVersion(job.App.Name, everyone: false) is null) return;
            int code = await _work.RemoveAccountCopyAsync(job);
            if (_work.DisplayVersion(job.App.Name, everyone: false) is not null) throw new InstallException(Reason(code));
        }
        finally
        {
            step.SavedSettings = settings.PutBack();
        }
    }

    /// <summary>An exit code is only a claim, so Windows' own list decides.</summary>
    private bool IsThere(RunStep step) => step.Job is not { } job ? _work.HasNet10
        : InstalledCopies.Find(job.App.Name, _work.DisplayVersion).Any(copy => copy.AllUsers == job.Everyone && copy.Version >= job.Version);

    private async Task WaitUntilClosedAsync(RunStep step)
    {
        if (step.Job is { App.OldOneRunsOn: true }) return;
        (_open, _skip, _patience) = (step, false, null);
        try
        {
            while (_work.OpenPrograms(step.Job!).Count > 0)
            {
                // An installer may cope with a running copy. An uninstaller can't.
                if (_patience-- <= 0 && step.Job is { App.UpdatesWhileOpen: true, KeepsOne: false }) return;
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
