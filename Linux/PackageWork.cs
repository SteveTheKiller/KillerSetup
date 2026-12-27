using System.ComponentModel;
using System.Diagnostics;
using KillerSetup.Features.Install;
using KillerSetup.Packages;

namespace KillerSetup.Services;

/// <summary>A run on this computer: packages through the system's package manager, and AppImages where there is none.</summary>
internal sealed class PackageWork : IInstallWork, IDisposable
{
    /// <summary>Where KillerSetup's own package puts the helper. Only root can change it there. The AppImage has none.</summary>
    internal const string Helper ="/opt/KillerSetup/install-packages";

    private AppImageDownloads? _downloads;

    public bool HasNet10 => true;   // no app needs it here
    public string? DisplayVersion(string app, bool everyone) => HostComputer.Installed(app, everyone);

    // In the user's cache, because /tmp is often in memory and these files are large.
    public Task<ReadyFile> DownloadAsync(AppJob? job, Action<long, long?> progress, CancellationToken cancel) =>
        (_downloads ??= new(Path.Combine(HostComputer.UserFolder("XDG_CACHE_HOME", ".cache"), "KillerSetup-" + Guid.NewGuid().ToString("N")))).AppAsync(job!, progress, cancel);

    /// <summary>Only an AppImage is for one account.</summary>
    public Task<int> InstallAsync(AppJob job, ReadyFile file) => Task.Run(() =>
    {
        try { HostComputer.Images.Install(job.App.Name, file.Path); }
        catch (IOException error) when (error.HResult == 28) { throw new InstallException(Problem.DiskFull, error); }
        return 0;
    });

    public Task<IElevatedWork> AskPermissionAsync()
    {
        if (!File.Exists(Helper)) throw new InstallException(Problem.NoHelper);
        // Without the desktop's own dialog pkexec would ask in a terminal, which may not be there.
        try { return PackageHelper.StartAsync(HostComputer.HasRights() ? new RootHelper(Helper) : new RootHelper("pkexec", "--disable-internal-agent", Helper)); }
        catch (Win32Exception error) { throw new InstallException(Problem.NoPermission, error); }
    }

    /// <summary>KillerMCP connects the AI apps of the account that runs this, so its package leaves that to the account.</summary>
    public async Task<bool> FinishAsync(AppJob job)
    {
        if (job is not { App.Name: "KillerMCP", IsNew: true }) return true;
        try
        {
            using var connect = Process.Start(new ProcessStartInfo("/usr/bin/killermcp-configure", ["register"]) { RedirectStandardInput = true });
            if (connect is null) return false;
            connect.StandardInput.Close();
            using var patience = new CancellationTokenSource(TimeSpan.FromMinutes(1));
            try { await connect.WaitForExitAsync(patience.Token); }
            catch (OperationCanceledException) { connect.Kill(entireProcessTree: true); return false; }
            return connect.ExitCode == 0;
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException) { return false; }
    }

    // Nothing is there twice under a package manager.
    public ISavedSettings SaveSettings(AppJob job) => throw new InstallException(Problem.Failed);
    public Task<int> RemoveAccountCopyAsync(AppJob job) => throw new InstallException(Problem.Failed);

    public IReadOnlyCollection<int> OpenPrograms(AppJob job) => RunningPrograms.Of(job.App.Name, HostComputer.Images.PathOf(job.App.Name));

    // No app has to close here.
    public bool AskToClose(AppJob job) => true;
    public Task PauseAsync(CancellationToken cancel) => Task.Delay(500, cancel);

    public void Dispose() => _downloads?.Dispose();

    private sealed class RootHelper : IHelperProcess
    {
        private readonly Process _process;

        internal RootHelper(string program, params string[] arguments) =>
            _process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardInput = true, RedirectStandardOutput = true })
                ?? throw new Win32Exception();

        public TextReader Answers => _process.StandardOutput;
        public TextWriter Requests => _process.StandardInput;

        public async Task<int> ExitCodeAsync()
        {
            await _process.WaitForExitAsync().ConfigureAwait(false);
            return _process.ExitCode;
        }

        public void Dispose() => _process.Dispose();
    }
}
