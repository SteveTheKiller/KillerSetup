namespace KillerSetup.Features.Wizard;

/// <summary>Where an icon lies: its middle from the box's top left, and its tilt in degrees.</summary>
public readonly record struct Rest(double X, double Y, double Tilt);

/// <summary>
/// The icons in the open box, in the order they went in. The first lies in the first place, the second in the second,
/// whichever apps they are, and each behind those before it. When one is taken out, the later ones each fall a place, so
/// no place is ever empty, and it goes back on top. Every icon has a small nudge and tilt of its own, which it keeps.
/// </summary>
public sealed class BoxPile(int? seed = null)
{
    /// <summary>The places from the bottom up, one for each app there is, in the box's own size, 210 wide. The pile goes to
    /// and fro across the box, so the next place is always near the last one and clearly higher. The first two stand
    /// behind the front wall, which hides about a fifth of the first, and the third is just clear of it.</summary>
    public static IReadOnlyList<(double X, double Y)> Places { get; } =
        [(82, 52), (122, 43), (145, 25), (112, 10), (79, 2), (56, -12), (100, -24), (124, -32)];

    private const double Nudge = 2.5;

    private readonly Random _chance = seed is { } fixedSeed ? new Random(fixedSeed) : new Random();
    private readonly List<object> _order = [];
    private readonly Dictionary<object, Rest> _own = [], _resting = [];

    public IReadOnlyDictionary<object, Rest> Resting => _resting;

    /// <summary>What went out and in, and which ones fell to a lower place, from the bottom up, with where each had been.</summary>
    public sealed record Change(IReadOnlyList<object> Out, IReadOnlyList<(object Icon, Rest Before)> Moved, IReadOnlyList<object> In);

    /// <summary>Makes the pile hold exactly these icons. New ones go on top.</summary>
    public Change Hold(IReadOnlyCollection<object> icons)
    {
        List<object> leaving = [.. _order.Where(icon => !icons.Contains(icon))];
        foreach (object icon in leaving)
        {
            _order.Remove(icon);
            _own.Remove(icon);
            _resting.Remove(icon);
        }

        var moved = new List<(object, Rest)>();
        for (int i = 0; i < _order.Count; i++)
        {
            var before = _resting[_order[i]];
            if (Lie(i) != before) moved.Add((_order[i], before));
        }

        List<object> coming = [.. icons.Where(icon => !_order.Contains(icon))];
        foreach (object icon in coming)
        {
            _order.Add(icon);
            _own[icon] = new(Between(-Nudge, Nudge), Between(-Nudge, Nudge), Between(3, 9) * (_chance.Next(2) == 0 ? -1 : 1));
            Lie(_order.Count - 1);
        }
        return new(leaving, moved, coming);
    }

    private Rest Lie(int index)
    {
        var place = Places[Math.Min(index, Places.Count - 1)];
        var own = _own[_order[index]];
        return _resting[_order[index]] = new(place.X + own.X, place.Y + own.Y, own.Tilt);
    }

    private double Between(double from, double to) => from + _chance.NextDouble() * (to - from);
}
