namespace KillerSetup.Features.Wizard;

/// <summary>What the Welcome page says is on this computer. It is null until every app was looked for, so the page never
/// says that nothing is here before that is known.</summary>
/// <param name="Apps">The installed ones, in the list's order.</param>
/// <param name="HasNet10">Null where no app needs it.</param>
public sealed record FoundHere(IReadOnlyList<AppChoice> Apps, bool? HasNet10)
{
    public static FoundHere? In(IReadOnlyList<AppChoice> apps, bool hasNet10) =>
        apps.All(app => app.IsFound || app.App.Missing is not null)
            ? new([.. apps.Where(app => app.Copies.Count > 0)], apps.Any(app => app.App.NeedsNet10) ? hasNet10 : null) : null;
}
