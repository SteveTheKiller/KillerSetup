using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using KillerFamily.Deployment;
using KillerSetup.Features.Catalog;
using KillerSetup.Features.Install;

namespace KillerSetup.Services;

/// <summary>A run on this computer.</summary>
internal sealed class InstallWork : IInstallWork, IDisposable
{
    private readonly Downloads _downloads = new(Path.Combine(Path.GetTempPath(), "KillerSetup-" + Guid.NewGuid().ToString("N")));

    public bool HasNet10 => DotNet.Has10(InstalledDotNet.DesktopVersions());
    public string? DisplayVersion(string app, bool everyone) => UninstallEntries.DisplayVersion(app, everyone);

    public Task<ReadyFile> DownloadAsync(AppJob? job, Action<long> progress, CancellationToken cancel) =>
        job is null ? _downloads.Net10Async(progress, cancel) : _downloads.AppAsync(job, progress, cancel);

    public Task<int> InstallAsync(AppJob job, ReadyFile file)
    {
        // As administrator the installer would put the app there for everyone.
        if (InstallerExitCodes.IsElevated()) throw new InstallException(Problem.RunsAsAdministrator);
        return Task.Run(() =>
        {
            try { return InstallerProcess.Run(file.Path, net10: false); }
            catch (Exception error) when (error is IOException or Win32Exception) { return InstallerExitCodes.FromException(error); }
        });
    }

    public Task<IElevatedWork> AskPermissionAsync() => ElevatedConnection.StartAsync();

    public bool IsOpen(AppJob job)
    {
        var running = Running(job);
        foreach (var process in running) process.Dispose();
        return running.Count > 0;
    }

    /// <summary>The same as the X of its window, so the app can still ask about unsaved work.</summary>
    public void AskToClose(AppJob job)
    {
        foreach (var process in Running(job))
            using (process)
                try { process.CloseMainWindow(); }
                catch (InvalidOperationException) { }   // it has just ended
    }

    public Task PauseAsync(CancellationToken cancel) => Task.Delay(500, cancel);

    /// <summary>The programs that run from the installed copy's folder. A portable copy elsewhere is no obstacle.</summary>
    private static List<Process> Running(AppJob job)
    {
        if (UninstallEntries.Folder(job.App.Name, job.Everyone) is not { } folder) return [];
        folder = folder.TrimEnd('\\') + "\\";
        var found = new List<Process>();
        foreach (var process in Process.GetProcesses())
        {
            if (process.ProcessName.StartsWith(job.App.Name, StringComparison.OrdinalIgnoreCase) && PathOf(process) is { } path
                && path.StartsWith(folder, StringComparison.OrdinalIgnoreCase)) found.Add(process);
            else process.Dispose();
        }
        return found;
    }

    private static string? PathOf(Process process)
    {
        // Process.MainModule is refused for a program that runs as administrator. This much is allowed for it as well.
        using var running = new UpdateProcess(OpenProcess(0x1000 /* PROCESS_QUERY_LIMITED_INFORMATION */, false, process.Id));
        // Another account's program doesn't tell. Its installer notices it all the same.
        try { return running.Path; }
        catch (Win32Exception) { return null; }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int id);

    public void Dispose() => _downloads.Dispose();
}
