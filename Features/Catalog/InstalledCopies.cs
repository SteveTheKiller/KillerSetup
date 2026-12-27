namespace KillerSetup.Features.Catalog;

public sealed record InstalledCopy(Version Version, bool AllUsers);

/// <summary>The copies of an app that Windows lists as installed. A portable copy has no entry, so it is never seen.</summary>
public static class InstalledCopies
{
    /// <param name="displayVersion">The version in the app's uninstall entry, for all users or for this account.</param>
    public static IReadOnlyList<InstalledCopy> Find(string app, Func<string, bool, string?> displayVersion)
    {
        var copies = new List<InstalledCopy>();
        foreach (bool allUsers in new[] { true, false })
            if (Version.TryParse(displayVersion(app, allUsers), out var version))
                copies.Add(new(new Version(version.Major, version.Minor, Math.Max(0, version.Build)), allUsers));
        return copies;
    }
}
