using KillerSetup.Features.Catalog;
using KillerSetup.Features.Install;

namespace KillerSetup.Services;

/// <summary>What the window asks of the system it runs on. This is Windows; Linux/HostComputer.cs is the other one.</summary>
internal static class HostComputer
{
    internal static IReadOnlyList<KillerApp> Apps => KillerApps.All;
    internal static IReleases Releases(System.Net.Http.HttpMessageHandler? network) => new GitHubReleases(network);

    /// <summary>The version of an installed app, for everyone or for the person who is signed in.</summary>
    internal static string? Installed(string app, bool everyone) =>
        SignedInPerson.Here.DisplayVersion(app, everyone, UninstallEntries.DisplayVersion, UninstallEntries.DisplayVersionOf);
    internal static bool IsForSomeoneElse() => SignedInPerson.Here.IsSomeoneElse;
    internal static Computer Here() => new(DotNet.Has10(DotNetVersions()), CanElevate(), NeverAsks(), IsElevated(), IsForSomeoneElse());
    internal static IReadOnlyList<string> DotNetVersions() => InstalledDotNet.DesktopVersions();
    internal static bool CanElevate() => AccountRights.IsAdministratorAccount();
    internal static bool NeverAsks() => AccountRights.IsAlwaysAdministrator();
    internal static bool IsElevated() => KillerFamily.Deployment.InstallerExitCodes.IsElevated();
    /// <summary>Nothing has to be asked for here.</summary>
    internal static bool HasRights() => IsElevated();
    internal static IInstallWork Work() => new InstallWork();
    /// <summary>The program beside the account's own KillerMCP, which is never installed for everyone.</summary>
    internal static Features.AiApps.IAiApps AiApps() => Features.AiApps.KillerMcpApps.At(
        UninstallEntries.Folder("KillerMCP", allUsers: false) is { } folder ? System.IO.Path.Combine(folder, "KillerMCP.Configure.exe") : null);
    internal static IOwnPackage? OwnPackage() => null;

    /// <summary>The program's own file, for its checksum on the About card.</summary>
    internal static string OwnFile => typeof(HostComputer).Assembly.Location;
}
