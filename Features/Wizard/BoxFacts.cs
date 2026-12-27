namespace KillerSetup.Features.Wizard;

/// <summary>One line under the box. Its words are Str_Box_ and the key.</summary>
public sealed record BoxFact(string Key, long? Megabytes = null);

/// <summary>What is true about the ticked apps before anything is installed.</summary>
public static class BoxFacts
{
    /// <param name="canTick">Whether any app can be ticked. Without a network, or with every app current, none can.</param>
    /// <param name="neverAsks">Windows asks for no permission on this computer.</param>
    public static IReadOnlyList<BoxFact> For(IReadOnlyCollection<AppChoice> chosen, bool net10Missing, bool canTick = true, bool neverAsks = false)
    {
        if (chosen.Count == 0) return canTick ? [new("Empty")] : [];
        var facts = new List<BoxFact>();
        // A sum with a missing part would be wrong, so there is no line then.
        if (chosen.Where(app => !app.OnlyRemoves).ToList() is { Count: > 0 } fetched && fetched.All(app => app.Size is not null))
            facts.Add(new("Size", Math.Max(1, (long)Math.Round(fetched.Sum(app => app.Size!.Value) / (1024.0 * 1024)))));
        bool net10 = net10Missing && chosen.Any(app => app.App.NeedsNet10);
        if (net10) facts.Add(new("Net10"));
        if (!neverAsks && (net10 || chosen.Any(app => app.Copies.Any(copy => copy.AllUsers && copy.Version < app.Latest) || app.Copies.Count == 0 && app.ForEveryone)))
            facts.Add(new("Permission"));
        return facts;
    }
}
