using System.Diagnostics;
using KillerSetup.Features.Catalog;
using KillerSetup.Features.Install;
using KillerSetup.Packages;

namespace KillerSetup.Services;

/// <summary>What the window asks of the system it runs on. This is Linux; Services/HostComputer.cs is the other one.</summary>
internal static class HostComputer
{
    /// <summary>Tests put another system in its place.</summary>
    internal static PackageKind Kind { get; set; } = PackageSystem.Detect(File.Exists);

    internal static IReadOnlyList<KillerApp> Apps => LinuxApps.For(Kind);

    internal static AppImages Images { get; } = new(Home, UserFolder("XDG_DATA_HOME", ".local/share"), Unpack);

    /// <summary>A package manager gets its repository's version. GitHub's is for AppImages.</summary>
    internal static IReleases Releases(HttpMessageHandler? network) => Kind == PackageKind.AppImage ? new GitHubReleases(network) : new PackageRepository(Kind, network);

    internal static string? Installed(string app, bool everyone) => Kind != PackageKind.AppImage ? new InstalledPackages(Kind, (program, arguments) => Ask(program, arguments)).Version(app, everyone)
        : everyone ? null : Images.Version(app);

    /// <summary>No app needs one here.</summary>
    internal static IReadOnlyList<string> DotNetVersions() => [];

    /// <summary>The system's own dialog takes an administrator's password from any account.</summary>
    internal static bool CanElevate() => true;
    internal static bool NeverAsks() => false;
    internal static bool IsElevated() => false;
    internal static bool IsForSomeoneElse() => false;
    /// <summary>This is root, so nothing has to be asked for.</summary>
    internal static bool HasRights() => Environment.IsPrivilegedProcess;
    internal static IInstallWork Work() => new PackageWork();
    /// <summary>The package puts it here. There is no KillerMCP AppImage.</summary>
    internal static Features.AiApps.IAiApps AiApps() => Features.AiApps.KillerMcpApps.At("/usr/bin/killermcp-configure");

    internal static void CopyText(string text) => KillerFamily.Compat.Clipboard.SetText(text);

    /// <summary>Opens an AI app's settings file in the user's editor. False when that didn't work. Never through .NET, which would
    /// start a file that is marked as a program.</summary>
    internal static async Task<bool> OpenSettings(string file)
    {
        if (!File.Exists(file)) return false;
        try
        {
            using var opener = Process.Start(new ProcessStartInfo("xdg-open", [file]));
            if (opener is null) return false;
            // It ends at once when the desktop has no editor for the file. On some desktops it stays as long as the editor.
            using var patience = new CancellationTokenSource(3000);
            try { await opener.WaitForExitAsync(patience.Token); }
            catch (OperationCanceledException) { return true; }
            return opener.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    /// <summary>What an AppImage needs first on a system with a package manager. A package of ours has its helper with it.</summary>
    internal static IOwnPackage? OwnPackage()
    {
        if (Kind == PackageKind.AppImage || File.Exists(PackageWork.Helper) || AppInfo.Version is not { } version) return null;
        bool suse = File.Exists("/usr/bin/zypper")
            && (!File.Exists("/usr/bin/dnf") || File.ReadLines("/etc/os-release").Any(line => line.StartsWith("ID", StringComparison.Ordinal) && line.Contains("suse", StringComparison.OrdinalIgnoreCase)));
        string downloads = Path.Combine(Home, "Downloads");
        return new OwnPackage(Kind, version, suse, Path.Combine(UserFolder("XDG_CACHE_HOME", ".cache"), "KillerSetup-" + Guid.NewGuid().ToString("N")),
            Directory.Exists(downloads) ? downloads : Home, Run, () => File.Exists(PackageWork.Helper), open: OpenInstalled);
    }

    private static async Task<int> Run(string program, string[] arguments)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardInput = true });
            if (process is null) return -1;
            process.StandardInput.Close();
            await process.WaitForExitAsync();
            return process.ExitCode;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException) { return -1; }
    }

    private static void OpenInstalled()
    {
        var start = new ProcessStartInfo("/usr/bin/killersetup");
        // The installed copy would take itself for this AppImage.
        foreach (string name in new[] { "APPIMAGE", "APPDIR", "ARGV0", "OWD" }) start.Environment.Remove(name);
        try { using (Process.Start(start)) { } }
        catch (System.ComponentModel.Win32Exception) { }   // it is in the menu
    }

    /// <summary>The program's own file, for its checksum on the About card. An AppImage runs from a folder that is gone
    /// when it ends, so there it is the AppImage.</summary>
    internal static string OwnFile => LinuxUpdateRules.RunningAppImage(Environment.GetEnvironmentVariable("APPIMAGE"),
        Environment.GetEnvironmentVariable("APPDIR"), Environment.ProcessPath) ?? Environment.ProcessPath!;

    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>One of the user's folders. A setting that isn't a full path doesn't count.</summary>
    internal static string UserFolder(string setting, string usual) =>
        Environment.GetEnvironmentVariable(setting) is { Length: > 0 } set && Path.IsPathRooted(set) ? set : Path.Combine(Home, usual);

    /// <summary>The files at the top of an AppImage. Its own starter unpacks them, which also works where AppImages can't start.</summary>
    private static Dictionary<string, byte[]> Unpack(string image, string pattern)
    {
        var files = new Dictionary<string, byte[]>();
        string? folder = null;
        try
        {
            folder = Directory.CreateTempSubdirectory("KillerSetup-").FullName;
            if (Ask(image, ["--appimage-extract", pattern], folder) is null) return files;
            foreach (string file in Directory.EnumerateFiles(Path.Combine(folder, "squashfs-root")))
                if (File.Exists(file)) files[Path.GetFileName(file)] = File.ReadAllBytes(file);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        finally { try { if (folder is not null) Directory.Delete(folder, recursive: true); } catch (IOException) { } }
        return files;
    }

    private static string? Ask(string program, string[] arguments, string folder = "")
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = folder });
            if (process is null) return null;
            var output = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();   // a full error pipe would stall it
            // No answer reads as not installed, so this is patient. Nothing waits for it but the row.
            if (!process.WaitForExit(30_000)) { process.Kill(entireProcessTree: true); return null; }
            return process.ExitCode == 0 ? output.GetAwaiter().GetResult() : null;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException or IOException) { return null; }
    }
}
