using KillerSetup.Features.Catalog;
using KillerSetup.Features.Wizard;

namespace KillerSetup.Features.Install;

/// <summary>One app to install or update. For everyone means the copy all accounts share, which takes administrator rights.</summary>
/// <param name="IsNew">There was no copy of it when it was chosen.</param>
/// <param name="KeepsOne">It is there twice. The copy for everyone is brought up to date and this account's is removed.</param>
/// <param name="IsCurrent">The copy that stays is already this version, so nothing is fetched and Windows isn't asked.</param>
public sealed record AppJob(KillerApp App, Version Version, string Tag, bool Everyone, bool IsNew = false, bool KeepsOne = false, bool IsCurrent = false)
{
    internal bool NeedsPermission => Everyone && !IsCurrent;
}

/// <summary>What a run does, in its order: .NET 10 first, then the apps for everyone, then the ones for this account.</summary>
public sealed record InstallPlan(bool Net10, IReadOnlyList<AppJob> Apps)
{
    /// <summary>Whether Windows asks for permission. It asks once, for all of it together.</summary>
    public bool NeedsPermission => Net10 || Apps.Any(job => job.NeedsPermission);

    /// <summary>An update keeps the kind of copy that is there. A new app is for this account, unless it is a package or
    /// Windows never asks here.</summary>
    public static InstallPlan For(IEnumerable<AppChoice> chosen, Computer computer)
    {
        var apps = chosen.Where(app => app.CanChoose)
            .Select(app => new AppJob(app.App, app.Latest!, app.Tag!, app.ForEveryone, IsNew: app.Copies.Count == 0, app.KeepsOne, app.OnlyRemoves))
            .OrderByDescending(job => job.Everyone).ToList();
        return new(!computer.HasNet10 && apps.Any(job => job.App.NeedsNet10), apps);
    }
}
