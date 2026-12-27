using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using KillerFamily.Deployment;
using KillerSetup.Features.Install;

namespace KillerSetup.Services;

/// <summary>
/// The copy of KillerSetup that Windows gives administrator rights. It has no window. It takes ElevatedJobs from a pipe,
/// and its only argument is that pipe's name. It ends when the window's side is gone.
/// </summary>
internal static class ElevatedCopy
{
    internal const string Argument = "--elevated";
    private const long MostBytes = 400L * 1024 * 1024;

    internal static int Run(string pipeName)
    {
        if (!InstallerExitCodes.IsElevated() || !Guid.TryParseExact(pipeName, "N", out _)) return InstallerExitCodes.AccessDenied;
        // From here on libraries come from Windows alone. What .NET itself loads before this is OwnCopy's part.
        if (!SetDefaultDllDirectories(0x800 /* LOAD_LIBRARY_SEARCH_SYSTEM32 */)) return InstallerExitCodes.Failure;
        ForgetRuntimeSettings();
        try
        {
            // The other side learns who this is and can't act as it.
            using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.None, TokenImpersonationLevel.Identification);
            pipe.Connect(30_000);
            // The window's own rights decide, not this copy's: with the built-in Administrator's password typed in, this one
            // would look the same for an account that has none.
            bool newApps = GetNamedPipeServerProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out uint window) && AccountRights.IsAdministratorsProgram((int)window);
            ElevatedJob.Serve(new StreamReader(pipe), new StreamWriter(pipe), UninstallEntries.DisplayVersion, Install, newApps);
            return InstallerExitCodes.Success;
        }
        catch (Exception error) when (error is IOException or TimeoutException or UnauthorizedAccessException) { return InstallerExitCodes.FromException(error); }
    }

    /// <summary>These variables make .NET load code of the user's choice, and an installer started here would inherit them.</summary>
    private static void ForgetRuntimeSettings()
    {
        string[] prefixes = ["DOTNET_", "CORECLR_", "COR_", "COMPLUS_", "APPDOMAIN_MANAGER_"];
        foreach (string name in Environment.GetEnvironmentVariables().Keys.Cast<string>().ToList())
            if (prefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                Environment.SetEnvironmentVariable(name, null);
    }

    private static int Install(ElevatedJob job, Func<PackageFile, bool> mayRun)
    {
        string? folder = null;
        try
        {
            folder = PrivateFolder();
            string program = Path.Combine(folder, job.FileName);
            using (var from = new FileStream(job.Path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (from.Length > MostBytes) return InstallerExitCodes.SecurityRejected;
                using var to = new FileStream(program, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                from.CopyTo(to);
            }
            // Held open against changes until the installer is done.
            using var held = new FileStream(program, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var hash = SHA256.Create();
            string is256 = BitConverter.ToString(hash.ComputeHash(held)).Replace("-", "");
            if (!string.Equals(is256, job.Sha256, StringComparison.OrdinalIgnoreCase) || !mayRun(PackageFile.Read(program)))
                return InstallerExitCodes.SecurityRejected;
            return InstallerProcess.Run(program, net10: job.What == ElevatedJob.Net10);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception) { return InstallerExitCodes.FromException(error); }
        finally
        {
            try { if (folder is not null) Directory.Delete(folder, recursive: true); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>A new folder that only administrators can write to. Its parent is one as well, so nobody can put another
    /// in its place.</summary>
    private static string PrivateFolder()
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "KillerSetup-" + Guid.NewGuid().ToString("N"));
        var administrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var rights = new DirectorySecurity();
        rights.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        rights.SetOwner(administrators);
        foreach (var who in new[] { administrators, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null) })
            rights.AddAccessRule(new(who, FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None, AccessControlType.Allow));
        Directory.CreateDirectory(folder, rights);
        return folder;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetDefaultDllDirectories(uint flags);

    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeServerProcessId(IntPtr pipe, out uint process);
}

/// <summary>Runs a checked installer without a window and waits for it. It is never stopped halfway.</summary>
internal static class InstallerProcess
{
    internal static int Run(string program, bool net10)
    {
        // Several of the apps are their own installer, and those look for /silent as the first argument.
        var start = new ProcessStartInfo(program, net10 ? "/install /quiet /norestart" : "/silent")
        { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory };
        using var installer = Process.Start(start) ?? throw new IOException("The installer didn't start.");
        installer.WaitForExit();
        return installer.ExitCode;
    }
}

/// <summary>The window's side of the pipe.</summary>
internal sealed class ElevatedConnection : IElevatedWork
{
    private readonly NamedPipeServerStream _pipe;
    private readonly StreamReader _answers;
    private readonly StreamWriter _jobs;
    private readonly OwnCopy _program;

    private ElevatedConnection(NamedPipeServerStream pipe, OwnCopy program) => (_pipe, _answers, _jobs, _program) = (pipe, new(pipe), new(pipe), program);

    /// <summary>Lets Windows ask, and waits for the copy it starts.</summary>
    internal static async Task<IElevatedWork> StartAsync()
    {
        string name = Guid.NewGuid().ToString("N");
        var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, OnlyThisAccountAndAdministrators());
        OwnCopy? program = null;
        try
        {
            program = await Task.Run(() => new OwnCopy(UpdateComputer.OwnPath(), Path.Combine(Path.GetTempPath(), "KillerSetup-" + Guid.NewGuid().ToString("N")))).ConfigureAwait(false);
            using var copy = await Task.Run(() => AskWindows(program.Program, name)).ConfigureAwait(false);
            var connected = pipe.WaitForConnectionAsync();
            var ended = Task.Run(() => copy.WaitForExit(60_000));
            if (await Task.WhenAny(connected, ended).ConfigureAwait(false) != connected) throw new InstallException(Problem.Failed);
            await connected.ConfigureAwait(false);
            if (!GetNamedPipeClientProcessId(pipe.SafePipeHandle.DangerousGetHandle(), out uint id) || id != copy.Id) throw new InstallException(Problem.Failed);
            return new ElevatedConnection(pipe, program);
        }
        catch { pipe.Dispose(); program?.Dispose(); throw; }
    }

    private static Process AskWindows(string program, string pipe)
    {
        var start = new ProcessStartInfo(program, ElevatedCopy.Argument + " " + pipe)
        { UseShellExecute = true, Verb = "runas", WorkingDirectory = Environment.SystemDirectory };
        try { return Process.Start(start) ?? throw new InstallException(Problem.Failed); }
        catch (Win32Exception error) { throw new InstallException(error.NativeErrorCode == InstallerExitCodes.Cancelled ? Problem.NoPermission : Problem.Failed, error); }
    }

    /// <summary>The administrator who says yes can be another person, with another account.</summary>
    private static PipeSecurity OnlyThisAccountAndAdministrators()
    {
        var rights = new PipeSecurity();
        using var me = WindowsIdentity.GetCurrent();
        rights.AddAccessRule(new(me.User!, PipeAccessRights.FullControl, AccessControlType.Allow));
        rights.AddAccessRule(new(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
        rights.AddAccessRule(new(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
        return rights;
    }

    public async Task<int> InstallAsync(AppJob? job, ReadyFile file)
    {
        try
        {
            await _jobs.WriteLineAsync(new ElevatedJob(job?.App.Name ?? ElevatedJob.Net10, file.Version, file.Sha256, file.Path).ToLine()).ConfigureAwait(false);
            await _jobs.FlushAsync().ConfigureAwait(false);
            string? answer = await _answers.ReadLineAsync().ConfigureAwait(false);
            return int.TryParse(answer, out int code) ? code : InstallerExitCodes.Failure;
        }
        catch (IOException) { return InstallerExitCodes.Failure; }   // that copy is gone
    }

    public void Dispose()
    {
        // That ends the copy, and then its file can go. The window doesn't wait for it.
        _pipe.Dispose();
        Task.Run(_program.Dispose);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeClientProcessId(IntPtr pipe, out uint process);
}
