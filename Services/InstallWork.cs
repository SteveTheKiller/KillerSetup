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
        // As administrator the installer would put the app there for everyone, unless it never does that.
        if (InstallerExitCodes.IsElevated() && !(job.App.OneAccountOnly && AccountRights.IsAlwaysAdministrator())) throw new InstallException(Problem.RunsAsAdministrator);
        return Task.Run(() =>
        {
            try { return InstallerProcess.Run(file.Path, net10: false); }
            catch (Exception error) when (error is IOException or Win32Exception) { return InstallerExitCodes.FromException(error); }
        });
    }

    public Task<IElevatedWork> AskPermissionAsync() => ElevatedConnection.StartAsync();

    public ISavedSettings SaveSettings(AppJob job) => SavedSettings.Save(@"Software\" + job.App.Name,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KillerSetup", "Saved settings"), job.App.Name);

    public Task<int> RemoveAccountCopyAsync(AppJob job)
    {
        // It is a program of the account's own, so it never gets rights the account doesn't always have.
        if (InstallerExitCodes.IsElevated() && !AccountRights.IsAlwaysAdministrator()) throw new InstallException(Problem.RunsAsAdministrator);
        if (UninstallEntries.QuietUninstall(job.App.Name, allUsers: false) is not { } uninstall) throw new InstallException(Problem.Failed);
        return Task.Run(async () =>
        {
            int code;
            try
            {
                using var uninstaller = Process.Start(new ProcessStartInfo(uninstall.Program, uninstall.Arguments)
                { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory }) ?? throw new IOException("The uninstaller didn't start.");
                uninstaller.WaitForExit();
                code = uninstaller.ExitCode;
            }
            catch (Exception error) when (error is IOException or Win32Exception) { return InstallerExitCodes.FromException(error); }
            // Some leave the work to a second program. The entry in Windows' list is the last thing that goes, after the settings.
            var waited = Stopwatch.StartNew();
            while (code != InstallerExitCodes.Busy && DisplayVersion(job.App.Name, everyone: false) is not null && waited.Elapsed < TimeSpan.FromMinutes(1)) await Task.Delay(250).ConfigureAwait(false);
            return code;
        });
    }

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
        var folders = (job.KeepsOne ? new[] { true, false } : [job.Everyone]).Select(everyone => UninstallEntries.Folder(job.App.Name, everyone))
            .OfType<string>().Select(folder => folder.TrimEnd('\\') + "\\").ToList();
        if (folders.Count == 0) return [];
        var found = new List<Process>();
        foreach (var process in Process.GetProcesses())
        {
            if (process.ProcessName.StartsWith(job.App.Name, StringComparison.OrdinalIgnoreCase) && PathOf(process) is { } path
                && folders.Any(folder => path.StartsWith(folder, StringComparison.OrdinalIgnoreCase))) found.Add(process);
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
