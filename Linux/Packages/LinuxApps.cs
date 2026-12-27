using KillerSetup.Features.Catalog;

namespace KillerSetup.Packages;

/// <summary>The catalog as a Linux computer has it: the same apps in the same order, each with the file its releases
/// carry for this system, or with the reason why there is none.</summary>
public static class LinuxApps
{
    private static readonly string[] NoVersion = ["KillerShell", "KillerBench"], NoAppImage = ["KillerMCP"];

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
        Missing = NoVersion.Contains(app.Name) ? MissingBuild.Version
            : kind == PackageKind.AppImage && NoAppImage.Contains(app.Name) ? MissingBuild.AppImage : null,
    })];
}
