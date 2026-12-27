using KillerSetup.Features.Install;

namespace KillerSetup.Services;

/// <summary>A run on this computer. The installing part isn't written yet, so every app ends as not installed.</summary>
internal sealed class PackageWork : IInstallWork
{
    public bool HasNet10 => true;   // no app needs it here
    public string? DisplayVersion(string app, bool everyone) => HostComputer.Installed(app, everyone);
    public Task<ReadyFile> DownloadAsync(AppJob? job, Action<long> progress, CancellationToken cancel) => throw new InstallException(Problem.Failed);
    public Task<int> InstallAsync(AppJob job, ReadyFile file) => throw new InstallException(Problem.Failed);
    public Task<IElevatedWork> AskPermissionAsync() => throw new InstallException(Problem.NoPermission);
    // Nothing is there twice under a package manager.
    public ISavedSettings SaveSettings(AppJob job) => throw new InstallException(Problem.Failed);
    public Task<int> RemoveAccountCopyAsync(AppJob job) => throw new InstallException(Problem.Failed);
    public IReadOnlyCollection<int> OpenPrograms(AppJob job) => [];
    public bool AskToClose(AppJob job) => true;
    public Task PauseAsync(CancellationToken cancel) => Task.Delay(500, cancel);
}
