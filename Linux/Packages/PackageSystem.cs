namespace KillerSetup.Packages;

/// <summary>How this computer installs programs.</summary>
public enum PackageKind { Deb, Rpm, AppImage }

public static class PackageSystem
{
    /// <summary>The package manager that is there decides. Where there is none we have a repository for, or where the
    /// system can't be written to, the apps are AppImages in the user's own folder.</summary>
    /// <param name="exists">Whether a file is there. Tests put another computer in its place.</param>
    public static PackageKind Detect(Func<string, bool> exists)
    {
        // Their package managers are there too, and either refuse or change nothing until a restart.
        if (exists("/run/ostree-booted") || exists("/usr/sbin/transactional-update")) return PackageKind.AppImage;
        if (exists("/usr/bin/apt-get") && exists("/usr/bin/dpkg-query")) return PackageKind.Deb;
        if (exists("/usr/bin/rpm") && (exists("/usr/bin/dnf") || exists("/usr/bin/zypper"))) return PackageKind.Rpm;
        return PackageKind.AppImage;
    }
}
