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

    /// <summary>What runs as root. The file lies where any program of the user can change it, also while the system asks for the
    /// password. So root copies it first, checks the copy against the hash from the signed list, and installs that one.
    /// It gets the file, what to call it, the hash, and the package manager with its arguments.</summary>
    internal static readonly string Script = """
        d=$(mktemp -d /var/tmp/killersetup.XXXXXXXXXX) || exit 1
        trap 'rm -rf "$d"' EXIT
        f=$d/$2
        cp -- "$1" "$f" && printf '%s  %s\n' "$3" "$f" | sha256sum -c --status || exit 65
        shift 3
        "$@" "$f"
        """.Replace("\r", "");   // this file's own line ends, on a Windows checkout
    private const int NotTheSame = 65;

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
        int code = await run("pkexec", ["--disable-internal-agent", "/bin/sh", "-c", Script, "killersetup", file.Path, name, file.Sha256, .. manager]);
        if (code == 0 && isThere())
        {
            // Plasma looked for this icon while only the AppImage was there, and remembers until the next sign-in that there is
            // none. The menu and the taskbar would show a blank page.
            await run("dbus-send", ["--session", "--type=signal", "/KIconLoader", "org.kde.KIconLoader.iconChanged", "int32:0"]);
            return null;
        }

        if (code == NotTheSame) throw new InstallException(Problem.NotVerified);
        string kept = Path.Combine(keepIn, name);
        try
        {
            File.Move(file.Path, kept, overwrite: true);
            // The page says that this file was checked.
            byte[] now;
            await using (var there = File.OpenRead(kept)) now = await System.Security.Cryptography.SHA256.HashDataAsync(there, cancel);
            if (Convert.ToHexString(now).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase)) return kept;
            File.Delete(kept);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { throw new InstallException(Problem.Failed, error); }
        throw new InstallException(Problem.NotVerified);
    }

    public void Open() => open?.Invoke();
}
