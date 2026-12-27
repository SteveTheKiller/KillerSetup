using KillerSetup.Features.Catalog;

namespace KillerSetup.Packages;

/// <summary>The catalog as a Linux computer has it: the same apps in the same order, each with the file its releases
/// carry for this system, and with what to say when there is none. Which apps that is, their releases decide.</summary>
public static class LinuxApps
{
    public static IReadOnlyList<KillerApp> For(PackageKind kind) => [.. KillerApps.All.Select(app => app with
    {
        Installer = app.Name + kind switch
        {
            PackageKind.Deb => "-linux-amd64.deb",
            PackageKind.Rpm => "-linux-x86_64.rpm",
            _ => "-x86_64.AppImage",
        },
        IsPackage = kind != PackageKind.AppImage,
        OneAccountOnly = kind == PackageKind.AppImage,
        OldOneRunsOn = true,
        NeedsNet10 = false,   // each program carries what it runs on
        // KillerMCP comes as a package or an archive, so where there is no AppImage of it, there is still a Linux version.
        WithoutFile = kind == PackageKind.AppImage && app.Name == "KillerMCP" ? MissingBuild.AppImage : MissingBuild.Version,
    })];
}
