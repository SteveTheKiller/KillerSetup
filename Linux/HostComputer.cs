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

    /// <summary>A package manager gets its repository's version. GitHub's is for AppImages.</summary>
    internal static IReleases Releases(HttpMessageHandler? network) => Kind == PackageKind.AppImage ? new GitHubReleases(network) : new PackageRepository(Kind, network);
    internal static string? Installed(string app, bool everyone) => new InstalledPackages(Kind, Ask).Version(app, everyone);

    /// <summary>No app needs one here.</summary>
    internal static IReadOnlyList<string> DotNetVersions() => [];

    /// <summary>The system's own dialog takes an administrator's password from any account.</summary>
    internal static bool CanElevate() => true;
    internal static bool NeverAsks() => false;
    internal static IInstallWork Work() => new PackageWork();

    /// <summary>The program's own file, for its checksum on the About card. An AppImage runs from a folder that is gone
    /// when it ends, so there it is the AppImage.</summary>
    internal static string OwnFile => LinuxUpdateRules.RunningAppImage(Environment.GetEnvironmentVariable("APPIMAGE"),
        Environment.GetEnvironmentVariable("APPDIR"), Environment.ProcessPath) ?? Environment.ProcessPath!;

    private static string? Ask(string program, string[] arguments)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardOutput = true, RedirectStandardError = true });
            if (process is null) return null;
            var output = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();   // a full error pipe would stall it
            if (!process.WaitForExit(5000)) { process.Kill(entireProcessTree: true); return null; }
            return process.ExitCode == 0 ? output.GetAwaiter().GetResult() : null;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException or IOException) { return null; }
    }
}
