using KillerSetup.Features.Catalog;
using KillerSetup.Features.Wizard;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>Where the icons lie in the box. Each rule is tried on many piles, each with its own fixed seed.</summary>
public class BoxPileTests
{
    private const int Piles = 200;

    /// <summary>A pile that apps 1, 2, 3 and so on went into, one click at a time.</summary>
    private static BoxPile Filled(int seed, int apps)
    {
        var pile = new BoxPile(seed);
        for (int i = 1; i <= apps; i++) pile.Hold([.. Enumerable.Range(1, i).Cast<object>()]);
        return pile;
    }

    /// <summary>The place an icon lies in, counted from 1: the nearest one, and it has to be near.</summary>
    private static int PlaceOf(BoxPile pile, object icon)
    {
        var at = pile.Resting[icon];
        double Away((double X, double Y) place) => Math.Max(Math.Abs(place.X - at.X), Math.Abs(place.Y - at.Y));
        int nearest = Enumerable.Range(0, BoxPile.Places.Count).OrderBy(i => Away(BoxPile.Places[i])).First();
        Assert.InRange(Away(BoxPile.Places[nearest]), 0, 3);
        return nearest + 1;
    }

    private static int[] PlacesOf(BoxPile pile, params object[] icons) => [.. icons.Select(icon => PlaceOf(pile, icon))];

    [Fact]
    public void Taking_app_2_out_of_four_drops_the_later_ones_a_place_and_it_goes_back_on_top()
    {
        for (int seed = 0; seed < Piles; seed++)
        {
            var pile = Filled(seed, 4);
            Assert.Equal([1, 2, 3, 4], PlacesOf(pile, 1, 2, 3, 4));

            pile.Hold([1, 3, 4]);
            Assert.Equal([1, 2, 3], PlacesOf(pile, 1, 3, 4));

            // The page lists the apps in its own order, and that is not the order they went in.
            pile.Hold([1, 2, 3, 4]);
            Assert.Equal([1, 2, 3, 4], PlacesOf(pile, 1, 3, 4, 2));
        }
    }

    [Fact]
    public void The_nth_app_ticked_goes_to_the_nth_place_whichever_it_is()
    {
        for (int seed = 0; seed < Piles; seed++)
        {
            var order = new Random(seed);
            object[] apps = [.. Enumerable.Range(1, 8).OrderBy(_ => order.Next()).Cast<object>()];
            var pile = new BoxPile(seed);
            for (int n = 1; n <= apps.Length; n++)
            {
                pile.Hold([.. apps.Take(n).OrderBy(app => app)]);
                Assert.Equal(n, PlaceOf(pile, apps[n - 1]));
            }
        }
    }

    [Fact]
    public void Every_place_is_higher_than_the_one_before_so_moving_down_one_is_a_fall()
    {
        Assert.Equal(KillerApps.All.Count, BoxPile.Places.Count);
        for (int i = 1; i < BoxPile.Places.Count; i++)
        {
            Assert.InRange(BoxPile.Places[i - 1].Y - BoxPile.Places[i].Y, 6, 25);
            Assert.InRange(Math.Abs(BoxPile.Places[i - 1].X - BoxPile.Places[i].X), 0, 46);
        }
    }

    /// <summary>The front wall's top edge, in the box picture.</summary>
    private static double FrontEdge(double x) => 75 - 28 * Math.Abs(x - 101) / 74;

    [Fact]
    public void The_first_two_stand_behind_the_front_edge_and_the_first_is_the_lowest()
    {
        const double halfAnIcon = 26;
        Assert.All(BoxPile.Places.Skip(1), place => Assert.True(place.Y < BoxPile.Places[0].Y));
        // The front edge hides about a fifth of the first one, and it is all below the back corner of the opening, at 20.
        Assert.InRange(FrontEdge(BoxPile.Places[0].X) - BoxPile.Places[0].Y, 13, 18);
        Assert.True(BoxPile.Places[0].Y - halfAnIcon > 20);
        // The second stands behind the edge with only its foot.
        Assert.InRange(FrontEdge(BoxPile.Places[1].X) - BoxPile.Places[1].Y, 13, halfAnIcon);
    }

    [Fact]
    public void The_front_edge_does_not_cut_a_round_part_at_the_foot_of_the_third_one()
    {
        // KillerScan's radar: a circle 15 across from its middle, down and to the right of the icon's.
        var (x, y) = (BoxPile.Places[2].X + 10.6, BoxPile.Places[2].Y + 10.9);
        const double steepness = 28.0 / 74;
        double clear = (FrontEdge(x) - y) / Math.Sqrt(1 + steepness * steepness);
        Assert.True(clear >= 15, $"The edge is {clear:0.0} from the middle of the radar");
    }

    [Fact]
    public void An_icon_keeps_its_own_tilt_and_nudge_when_it_moves_down()
    {
        for (int seed = 0; seed < Piles; seed++)
        {
            var pile = Filled(seed, 8);
            var before = pile.Resting.ToDictionary(at => at.Key, at => at.Value);
            pile.Hold([1, 3, 4, 5, 6, 7, 8]);
            for (int app = 3; app <= 8; app++)
            {
                Rest was = before[app], now = pile.Resting[app];
                var (from, to) = (BoxPile.Places[app - 1], BoxPile.Places[app - 2]);
                Assert.Equal(was.Tilt, now.Tilt);
                Assert.Equal(was.X - from.X, now.X - to.X, 6);
                Assert.Equal(was.Y - from.Y, now.Y - to.Y, 6);
            }
        }
    }

    [Fact]
    public void Only_the_ones_after_it_move_and_a_newcomer_moves_nobody()
    {
        var pile = Filled(4, 8);
        var change = pile.Hold([1, 2, 3, 4, 6, 7, 8]);
        Assert.Equal([5], change.Out);
        // From the bottom up, the order they fall in.
        Assert.Equal([6, 7, 8], change.Moved.Select(move => move.Icon));

        change = pile.Hold([1, 2, 3, 4, 5, 6, 7, 8]);
        Assert.Equal([5], change.In);
        Assert.Empty(change.Moved);
    }

    [Fact]
    public void The_tilts_are_small_and_differ_from_pile_to_pile()
    {
        Assert.Equal(Filled(7, 5).Resting.Values, Filled(7, 5).Resting.Values);
        Assert.NotEqual(Filled(7, 5).Resting.Values, Filled(8, 5).Resting.Values);
        for (int seed = 0; seed < Piles; seed++)
            Assert.All(Filled(seed, 8).Resting.Values, place => Assert.InRange(Math.Abs(place.Tilt), 2, 10));
    }

    [Fact]
    public void No_icon_is_buried_or_outside_the_box()
    {
        for (int seed = 0; seed < Piles; seed++)
        {
            var pile = Filled(seed, 8);
            for (int app = 1; app <= 8; app++)
            {
                var at = pile.Resting[app];
                Assert.InRange(at.X, 45, 160);
                Assert.InRange(at.Y, -60, 66);
                double seen = Seen(at, [.. Enumerable.Range(1, app - 1).Select(front => pile.Resting[front])]);
                Assert.True(seen >= .33, $"pile {seed}: {seen:P0} of icon {app} shows");
            }
        }
    }

    /// <summary>How much of an icon shows, from 0 to 1, past those in front of it and the box's front wall.</summary>
    private static double Seen(Rest icon, Rest[] front)
    {
        const double half = 26, step = 6.5;
        int seen = 0, all = 0;
        for (double x = icon.X - half; x <= icon.X + half; x += step)
            for (double y = icon.Y - half; y <= icon.Y + half; y += step)
            {
                all++;
                bool behindTheWall = y >= FrontEdge(x);
                if (!behindTheWall && front.All(other => Math.Abs(other.X - x) >= half || Math.Abs(other.Y - y) >= half)) seen++;
            }
        return (double)seen / all;
    }

    [Fact]
    public void The_box_holds_exactly_the_ticked_apps()
    {
        // Four are not installed, two have an update, and two are current, which no click can tick.
        AppChoice App(int i)
        {
            var app = new AppChoice(new("App" + i, "App.exe", "text"));
            if (i >= 4) app.Found([new InstalledCopy(new Version(i < 6 ? 1 : 2, 0, 0), false)]);
            app.Answered(new(new Version(2, 0, 0), "v2.0.0", null));
            return app;
        }
        var flow = new SetupFlow([.. Enumerable.Range(0, 8).Select(App)]);
        var pile = new BoxPile(3);
        var clicks = new Random(3);
        var held = new HashSet<object>();
        for (int i = 0; i < 600; i++)
        {
            // One click, or several before the box hears of it.
            for (int j = clicks.Next(1, 4); j > 0; j--)
            {
                var app = flow.Apps[clicks.Next(8)];
                app.IsChosen = !app.IsChosen;
            }
            var change = pile.Hold([.. flow.Chosen]);

            var ticked = flow.Apps.Where(app => app.IsChosen).ToList();
            Assert.Equal(ticked.Count, pile.Resting.Count);
            Assert.All(ticked, app => Assert.True(pile.Resting.ContainsKey(app)));
            Assert.DoesNotContain(flow.Apps[6], ticked);
            Assert.DoesNotContain(flow.Apps[7], ticked);
            // No place among them is empty.
            Assert.Equal(Enumerable.Range(1, ticked.Count), PlacesOf(pile, [.. ticked]).OrderBy(place => place));
            // The picture follows these three lists, so they have to add up to the same.
            Assert.All(change.Out, icon => Assert.True(held.Remove(icon)));
            Assert.All(change.Moved, move => Assert.Contains(move.Icon, held));
            Assert.All(change.In, icon => Assert.True(held.Add(icon)));
            Assert.True(held.SetEquals(pile.Resting.Keys));
        }
    }
}
