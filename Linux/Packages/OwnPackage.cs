using KillerSetup.Features.Install;

namespace KillerSetup.Packages;

/// <summary>Turns the AppImage into the package. The file comes from the release of this very version and is checked like an
/// app's. The system's package manager installs it, after the system has asked for permission once.</summary>
/// <param name="folder">Where it is fetched to.</param>
/// <param name="keepIn">Where the user finds it when the system didn't install it.</param>
/// <param name="run">Runs a program and gives its exit code.</param>
/// <param name="isThere">Whether the installed KillerSetup is there.</param>
/// <param name="network">Stands in for the network in tests, and signed for the check of the signature.</param>
public sealed class OwnPackage(PackageKind kind, string version, bool isSuse, string folder, string keepIn, Func<string, string[], Task<int>> run,
    Func<bool> isThere, HttpMessageHandler? network = null, Func<byte[], byte[], bool>? signed = null, Action? open = null) : IOwnPackage
{
    /// <summary>What it is called in a release, as for every Killer app. Linux/Package/build-packages.sh puts the version in.</summary>
    private static string FileName(PackageKind kind) => kind == PackageKind.Deb ? "KillerSetup-linux-amd64.deb" : "KillerSetup-linux-x86_64.rpm";

    public async Task<string?> InstallAsync(Action<long, long?> progress, Action installing, CancellationToken cancel)
    {
        string name = FileName(kind);
        using var downloads = new AppImageDownloads(folder, network, signed);
        var file = await downloads.AppAsync(new(new("KillerSetup", name, ""), Version.Parse(version), "v" + version, Everyone: true), progress, cancel);
        installing();
        string[] manager = kind == PackageKind.Deb ? ["/usr/bin/apt-get", "-y", "install"]
            : isSuse ? ["/usr/bin/zypper", "--non-interactive", "install", "--allow-unsigned-rpm"]   // the signed list has vouched for it
            : ["/usr/bin/dnf", "-y", "install"];
        // Without the desktop's own dialog pkexec would ask in a terminal, which may not be there.
        if (await run("pkexec", ["--disable-internal-agent", .. manager, file.Path]) == 0 && isThere())
        {
            // Plasma looked for this icon while only the AppImage was there, and remembers until the next sign-in that there is
            // none. The menu and the taskbar would show a blank page.
            await run("dbus-send", ["--session", "--type=signal", "/KIconLoader", "org.kde.KIconLoader.iconChanged", "int32:0"]);
            return null;
        }

        string kept = Path.Combine(keepIn, name);
        try { File.Move(file.Path, kept, overwrite: true); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { throw new InstallException(Problem.Failed, error); }
        return kept;
    }

    public void Open() => open?.Invoke();
}
