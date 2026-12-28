using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using KillerSetup.Features.Wizard;
using KillerSetup.Services;

namespace KillerSetup.Controls;

/// <summary>
/// The open box at the foot of the steps. A ticked app's icon drops into it, an unticked one is lifted out, and the lines
/// below say what is true about the apps in it. The box is two pictures with the icons between them, so an icon goes in
/// behind the front wall. It asks for the height of a full box and all its lines, so the window's minimum has room for both.
/// </summary>
public sealed class PackingBox : Panel
{
    private const double BoxWidth = 210, BoxHeight = 136, IconSize = 58, PileHeight = 88, Gap = 4;
    private const double FullHeight = PileHeight + BoxHeight;

    // An icon fades in where its fall begins. It hangs there for the first half of that, so it is seen before it moves.
    private const double FadeInMs = 110, HangMs = 60, SettleMs = 150, NextDropMs = 120, NextFallMs = 50;

    private sealed class Packed(AppChoice app)
    {
        internal readonly AppChoice App = app;
        internal readonly TranslateTransform Move = new();
        internal readonly RotateTransform Tilt = new();
        internal readonly AppPicture Picture = new() { App = app.Name, Width = IconSize, Height = IconSize, RenderTransformOrigin = GradientPoint.At(.5, .5) };
    }

    // It shrinks towards its top left corner, where it is placed. Avalonia would take the middle.
    private readonly Canvas _art = new() { Width = BoxWidth, Height = BoxHeight, IsHitTestVisible = false, RenderTransformOrigin = GradientPoint.At(0, 0) };
    private readonly Canvas _pile = new();
    private readonly StackPanel _lines = new();
    private readonly TranslateTransform _give = new();
    private readonly Dictionary<object, Packed> _packed = [];
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private readonly BoxPile _places = new(SeedForTests);
    private double _drop = PileHeight, _nextDrop;
    private int _behind;

    /// <summary>On a screen too low for the usual size, the box asks for less and is drawn smaller.</summary>
    internal bool IsTight { get; set; }

    /// <summary>Whether .NET 10 has to be fetched on this computer. Set before the first measure.</summary>
    internal bool Net10Missing { get; set; }

    /// <summary>Windows asks for no permission here.</summary>
    internal bool NeverAsks { get; set; }

    /// <summary>Makes the same pile every time, for tests. Set before the box is made.</summary>
    internal static int? SeedForTests { get; set; }

    /// <summary>The one place that decides whether anything here moves: the app's own switch, not Windows'. When it is
    /// off, an icon is in the box at once.</summary>
    private static bool Moves => Anim.Enabled;

    private double _linesHeight;

    public PackingBox()
    {
        ClipToBounds = false;
        AutomationProperties.SetLiveSetting(_lines, AutomationLiveSetting.Polite);
        _art.Children.Add(Wall("box"));
        _art.Children.Add(_pile);
        _art.Children.Add(Wall("box-front"));
        Children.Add(_art);
        Children.Add(_lines);
    }

    private static Image Wall(string name)
    {
        using var file = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/Box/" + name + ".png"))!.Stream;
        var picture = new BitmapImage();
        picture.BeginInit();
        picture.CacheOption = BitmapCacheOption.OnLoad;   // the stream closes here
        picture.StreamSource = file;
        picture.EndInit();
        var wall = new Image { Source = picture, Width = BoxWidth, Height = BoxHeight, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(wall, BitmapScalingMode.HighQuality);
        return wall;
    }

    /// <summary>Puts the ticked apps in the box and says what is true about them.</summary>
    /// <param name="facts">Off while installing: the lines are about what is still to come.</param>
    internal void Show(IReadOnlyCollection<AppChoice> chosen, bool canTick, bool facts = true)
    {
        var change = _places.Hold(chosen);
        for (int i = 0; i < change.Out.Count; i++)
        {
            var packed = _packed[change.Out[i]];
            _packed.Remove(change.Out[i]);
            // Several that leave at once go one after the other, as they came.
            if (i == 0 || !Moves) LiftOut(packed);
            else After(i * NextDropMs, () => LiftOut(packed));
        }
        for (int i = 0; i < change.Moved.Count; i++) FallAPlace(_packed[change.Moved[i].Icon], change.Moved[i].Before, i * NextFallMs);
        foreach (AppChoice app in change.In)
        {
            var packed = _packed[app] = new Packed(app);
            packed.Picture.RenderTransform = new TransformGroup { Children = { packed.Tilt, packed.Move } };
            _pile.Children.Add(packed.Picture);
            // Each one goes in behind those before it.
            Panel.SetZIndex(packed.Picture, --_behind);
            Place(packed);
            // The updates are ticked one by one as GitHub answers, often in the same moment, and still fall in turn.
            double now = _clock.Elapsed.TotalMilliseconds, start = Math.Max(now, _nextDrop);
            _nextDrop = start + NextDropMs;
            DropIn(packed, start - now);
        }
        Say(facts ? BoxFacts.For(chosen, Net10Missing, canTick, NeverAsks) : []);
    }

    private void Place(Packed packed)
    {
        var place = _places.Resting[packed.App];
        Canvas.SetLeft(packed.Picture, place.X - IconSize / 2);
        Canvas.SetTop(packed.Picture, place.Y - IconSize / 2);
        packed.Tilt.Angle = place.Tilt;
    }

    /// <summary>Falls from under the steps, a little faster the further it goes, lands, and settles. The box gives a
    /// little when it lands.</summary>
    private void DropIn(Packed packed, double wait)
    {
        if (!Moves) return;
        var (_, y, tilt) = _places.Resting[packed.App];
        double height = (_drop + y - IconSize / 2) * Anim.Travel, falls = wait + HangMs, landed = falls + 170 + height * 0.9;
        if (height <= 0) { Anim.FadeIn(packed.Picture); return; }

        packed.Move.BeginAnimation(TranslateTransform.YProperty, Frames((falls, -height, null), (landed, 0, Falling),
            (landed + SettleMs * .4, -5 * Anim.Travel, Rising), (landed + SettleMs, 0, Falling)));
        packed.Tilt.BeginAnimation(RotateTransform.AngleProperty, Frames((falls, tilt - 40 * Math.Sign(tilt), null), (landed, tilt, null)));
        packed.Picture.BeginAnimation(OpacityProperty, Frames((wait, 0, null), (wait + FadeInMs, 1, null)));
        // Two that land together are one push, so the later one takes over the animation of the earlier one.
        _give.BeginAnimation(TranslateTransform.YProperty, Frames((landed, 0, null), (landed + 50, 3 * Anim.Travel, Rising), (landed + 170, 0, Rising)),
            HandoffBehavior.Compose);
    }

    private static readonly IEasingFunction Falling = new QuadraticEase { EasingMode = EasingMode.EaseIn };
    private static readonly IEasingFunction Rising = new QuadraticEase { EasingMode = EasingMode.EaseOut };

    /// <summary>A motion through these moments. It stands at the first value until the first moment comes, and lets go of
    /// the property at the end, where the last value is the resting one.</summary>
    private static DoubleAnimationUsingKeyFrames Frames(params (double Ms, double Value, IEasingFunction? Ease)[] moments)
    {
        var motion = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        motion.KeyFrames.Add(new DiscreteDoubleKeyFrame(moments[0].Value, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        motion.KeyFrames.Add(new DiscreteDoubleKeyFrame(moments[0].Value, KeyTime.FromTimeSpan(Anim.Length(moments[0].Ms).TimeSpan)));
        foreach (var (ms, value, ease) in moments.Skip(1))
            motion.KeyFrames.Add(new EasingDoubleKeyFrame(value, KeyTime.FromTimeSpan(Anim.Length(ms).TimeSpan), ease));
        return motion;
    }

    private static void After(double ms, Action act)
    {
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = Anim.Length(ms).TimeSpan };
        timer.Tick += (_, _) => { timer.Stop(); act(); };
        timer.Start();
    }

    private void LiftOut(Packed packed)
    {
        if (!Moves) { _pile.Children.Remove(packed.Picture); return; }
        packed.Move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-34 * Anim.Travel, Anim.Length()) { EasingFunction = Rising });
        Anim.FadeOut(packed.Picture, () => _pile.Children.Remove(packed.Picture));
    }

    /// <summary>One below it is gone, so this one falls into the next place down, from wherever it is, which may still be in
    /// its first fall. They go one after the other, the lowest first.</summary>
    private void FallAPlace(Packed packed, Rest before, double wait)
    {
        var now = _places.Resting[packed.App];
        double aside = before.X - now.X + packed.Move.X, above = before.Y - now.Y + packed.Move.Y;
        Place(packed);
        if (!Moves) return;
        // The one that left is mostly out of the way first, so the fall is seen.
        wait += FadeInMs;
        double landed = wait + 190 + Math.Abs(above) * .9;
        packed.Move.BeginAnimation(TranslateTransform.XProperty, Frames((wait, aside, null), (landed, 0, null)));
        packed.Move.BeginAnimation(TranslateTransform.YProperty, Frames((wait, above, null), (landed, 0, Falling),
            (landed + SettleMs * .4, -3 * Anim.Travel, Rising), (landed + SettleMs, 0, Falling)));
    }

    private void Say(IReadOnlyList<BoxFact> facts)
    {
        _lines.Children.Clear();
        foreach (var fact in facts)
        {
            var line = new TextBlock
            {
                Text = string.Format(LocaleManager.Loc("Str_Box_" + fact.Key), fact.Megabytes),
                FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, Gap, 0, 0), HorizontalAlignment = HorizontalAlignment.Left,
            };
            line.SetResourceReference(TextBlock.ForegroundProperty, fact.Key == "Size" ? "TextBrush" : "MutedTextBrush");
            _lines.Children.Add(line);
        }
    }

    /// <summary>The height of every line there can be. It is kept free below the box, so the box stands still while the
    /// lines change.</summary>
    private double MostLines(double width)
    {
        double Tall(params BoxFact[] facts) => facts.Sum(fact => HeightOf(string.Format(LocaleManager.Loc("Str_Box_" + fact.Key), fact.Megabytes), width) + Gap);
        return Math.Max(Tall(new BoxFact("Empty")),
            Net10Missing ? Tall(new("Size", 8888), new("Net10"), new("Permission")) : Tall(new("Size", 8888), new("Permission")));
    }

    private double HeightOf(string text, double width)
    {
        var line = new TextBlock { Text = text, FontSize = 12, TextWrapping = TextWrapping.Wrap };
        TextOptions.SetTextFormattingMode(line, TextOptions.GetTextFormattingMode(this));
        line.FontFamily = (FontFamily)GetValue(TextBlock.FontFamilyProperty)!;
        line.Measure(new Size(width, double.PositiveInfinity));
        return line.DesiredSize.Height;
    }

    /// <summary>The narrowest width that takes no more lines, so a text that breaks has no single word left at its end.</summary>
    private double EvenWidth(string text, double width)
    {
        double height = HeightOf(text, width);
        if (double.IsInfinity(width) || height <= HeightOf("X", width)) return width;
        double narrow = width / 2, wide = width;
        while (wide - narrow > 2)
        {
            double middle = (narrow + wide) / 2;
            if (HeightOf(text, middle) > height) narrow = middle; else wide = middle;
        }
        return Math.Min(width, Math.Ceiling(wide) + 1);
    }

    protected override Size MeasureOverride(Size available)
    {
        foreach (TextBlock line in _lines.Children) line.MaxWidth = EvenWidth(line.Text ?? "", available.Width);
        _art.Measure(new Size(BoxWidth, BoxHeight));
        _lines.Measure(new Size(available.Width, double.PositiveInfinity));
        _linesHeight = MostLines(available.Width);
        double most = FullHeight * (IsTight ? .7 : 1) + _linesHeight;
        return new Size(double.IsInfinity(available.Width) ? BoxWidth : available.Width, Math.Min(most, available.Height));
    }

    protected override Size ArrangeOverride(Size final)
    {
        double lines = Math.Max(_linesHeight, _lines.DesiredSize.Height), room = final.Height - lines;
        _lines.Arrange(new Rect(0, final.Height - lines, final.Width, lines));
        // Only at a large app size on a small screen is there less room than a full box needs.
        double size = Math.Min(1, Math.Min(room / FullHeight, (final.Width + Gap) / BoxWidth));
        _art.Visibility = size < .35 ? Visibility.Hidden : Visibility.Visible;
        size = Math.Max(.01, size);
        _drop = room / size - BoxHeight;
        _art.RenderTransform = new TransformGroup { Children = { _give, new ScaleTransform(size, size) } };
        _art.Arrange(new Rect(-Gap, room - BoxHeight * size, BoxWidth, BoxHeight));
        return final;
    }
}
