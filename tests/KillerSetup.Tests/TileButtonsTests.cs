extern alias program;

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using Xunit;
using AppTile = program::KillerSetup.Controls.AppTile;
using AppWordmark = program::KillerSetup.Controls.AppWordmark;
using Catalog = program::KillerSetup.Features.Catalog;
using Look = program::KillerSetup.Services;
using MainWindow = program::KillerSetup.Shell.MainWindow;
using Wizard = program::KillerSetup.Features.Wizard;

namespace KillerSetup.Tests;

/// <summary>The buttons that stand on a tile, "Keep one" and "AI apps", never cover its words. The program's own tiles are laid
/// out for it in every language, without a window on the screen.</summary>
[Collection("The program")]
public class TileButtonsTests
{
    // The tiles' room in the smallest window, and in wider ones with the usual and the large picture.
    private const double Narrowest = 606;
    private static readonly double[] Widths = [Narrowest, 700, 1000];
    // What has to stay free between a button and a letter.
    private const double Air = 1;

    [Fact]
    public void A_button_on_a_tile_covers_none_of_its_words_in_any_language() => OnTiles(tiles =>
    {
        var covered = new List<string>();
        foreach (var theme in new[] { Look.Theme.Dark, Look.Theme.SE98 })
            foreach (Look.Locale language in Enum.GetValues(typeof(Look.Locale)))
            {
                tiles.Show(theme, language, twice: app => app != "KillerMCP");
                foreach (bool tight in new[] { false, true })
                    foreach (double width in tight ? [Narrowest] : Widths)
                        foreach (double taller in new[] { 0, 30, 260 })
                            covered.AddRange(tiles.LayOut(width, taller, tight).SelectMany(tile => tile.Covered()).Select(words => $"{theme} {language} {width}+{taller}{(tight ? " tight" : "")} {words}"));
            }
        Assert.True(covered.Count == 0, covered.Count + " covered\n" + string.Join("\n", covered.Take(60)));
    });

    [Fact]
    public void Only_the_row_with_the_button_grows() => OnTiles(tiles =>
    {
        foreach (var theme in new[] { Look.Theme.Dark, Look.Theme.SE98 })
        {
            tiles.Show(theme, Look.Locale.HeIL, twice: _ => false);
            var before = tiles.LayOut(Narrowest).ToDictionary(tile => tile.Name, tile => tile.Bounds.Size);
            tiles.Show(theme, Look.Locale.HeIL, twice: app => app == "KillerShell");
            var after = tiles.LayOut(Narrowest).ToDictionary(tile => tile.Name, tile => tile.Bounds.Size);
            Assert.True(after["KillerShell"].Height > before["KillerShell"].Height + 2, $"{theme}: {before["KillerShell"]} and then {after["KillerShell"]}");
            foreach (string beside in new[] { "KillerShell", "KillerScan" }) { before.Remove(beside); after.Remove(beside); }
            Assert.Equal(before, after);
        }
    });

    [Fact]
    public void A_tile_whose_words_dont_reach_the_button_stays_as_it_is() => OnTiles(tiles =>
    {
        tiles.Show(Look.Theme.Dark, Look.Locale.EnUS, twice: _ => false);
        var before = tiles.LayOut(Narrowest).Select(tile => tile.Bounds).ToList();
        tiles.Show(Look.Theme.Dark, Look.Locale.EnUS, twice: app => app == "KillerShell");
        Assert.Equal(before, tiles.LayOut(Narrowest).Select(tile => tile.Bounds));
    });

    private sealed class Tile(FrameworkElement parts, Visual list)
    {
        public string Name => ((Wizard.AppChoice)parts.DataContext).Name;
        public Rect Bounds => parts.TransformToAncestor(list).TransformBounds(new Rect(parts.RenderSize));

        public IEnumerable<string> Covered()
        {
            foreach (var button in Under<Button>(parts).Where(button => button.Name is "KeepOne" or "AiButton" && button.Visibility == Visibility.Visible))
            {
                var room = In(button, new Rect(button.RenderSize));
                room.Inflate(Air, Air);
                foreach (var name in Under<AppWordmark>(parts))
                    if (Meet(room, In(name, new Rect(name.RenderSize)))) yield return $"{Name}: {button.Name} {room} on the name {In(name, new Rect(name.RenderSize))}";
                foreach (var text in Under<TextBlock>(Under<AppTile>(parts).Single()).Where(text => text.Name is "About" or "StateLine" && Meet(room, In(text, new Rect(text.RenderSize)))))
                    foreach (var line in Lines(text))
                        if (Meet(room, In(text, line))) yield return $"{Name}: {button.Name} {room} on {text.Name} {In(text, line)}";
            }
        }

        private static bool Meet(Rect one, Rect other) => Rect.Intersect(one, other) is { IsEmpty: false, Width: > 0.5, Height: > 0.5 };
        private Rect In(Visual part, Rect area) => part.TransformToAncestor(parts).TransformBounds(area);

        /// <summary>Where the letters of each line are, from what the text has drawn.</summary>
        private static IEnumerable<Rect> Lines(TextBlock text)
        {
            static IEnumerable<Rect> In(Drawing part, Matrix place)
            {
                if (part is not DrawingGroup group) return part is GlyphRunDrawing { Bounds.IsEmpty: false } letters ? [Rect.Transform(letters.Bounds, place)] : [];
                if (group.Transform is { } own) place = own.Value * place;
                return group.Children.SelectMany(child => In(child, place));
            }
            return VisualTreeHelper.GetDrawing(text) is { } drawn ? In(drawn, Matrix.Identity) : [];
        }
    }

    private sealed class Tiles
    {
        private readonly ItemsControl _list;
        private readonly ContentControl _frame;

        public Tiles()
        {
            var window = new MainWindow();
            _list = window.AppList;
            // WPF lays nothing out in a window that was never shown, so the tiles stand in a frame with the window's own settings.
            ((ContentControl)_list.Parent).Content = null;
            _frame = new ContentControl { Resources = window.Resources, Content = _list, FontSize = window.FontSize, UseLayoutRounding = window.UseLayoutRounding };
            _frame.SetResourceReference(Control.FontFamilyProperty, "UiFont");
        }

        public void Show(Look.Theme theme, Look.Locale language, Func<string, bool> twice)
        {
            if (Look.ThemeManager.Current != theme) Look.ThemeManager.Apply(theme);
            Look.LocaleManager.Apply(language);
            _frame.FlowDirection = Look.LayoutDirection.Current;
            // The program tells its windows of a new theme and language. The frame isn't one, so it looks its words and colors up again.
            _frame.Content = null;
            _frame.Content = _list;
            foreach (Wizard.AppChoice app in _list.Items)
            {
                var latest = new Version(app.Name == "KillerMCP" ? "2.1.0" : "2.0.1");
                app.Found(twice(app.Name) ? [new(new(2, 0, 0), true), new(new(2, 0, 0), false)] : [new(latest, false)], new Catalog.Computer(HasNet10: true, CanElevate: true));
                app.Answered(new Catalog.ReleaseAnswer(latest, "v" + latest, null));
            }
            Settle();
        }

        /// <param name="taller">How much higher the page is than the tiles need.</param>
        public IReadOnlyList<Tile> LayOut(double width, double taller = 0, bool tight = false)
        {
            _frame.Measure(new Size(width, double.PositiveInfinity));
            foreach (var tile in Under<AppTile>(_list))
            {
                tile.ShowOwn(tight);
                // The paper under the words has no say in where they stand, and cutting it takes most of the time.
                foreach (var paper in Under<program::KillerSetup.Controls.CutFace>(tile)) paper.Visibility = Visibility.Collapsed;
            }
            foreach (var part in Under<UIElement>(_frame)) part.InvalidateMeasure();
            _frame.InvalidateMeasure();
            // More than once, because a large tile takes its large picture only when it has its size.
            for (int i = 0; i < 3; i++)
            {
                _frame.Measure(new Size(width, double.PositiveInfinity));
                _frame.Arrange(new Rect(0, 0, width, _frame.DesiredSize.Height + taller));
                _frame.UpdateLayout();
            }
            return [.. Under<AppTile>(_list).Select(tile => new Tile((FrameworkElement)VisualTreeHelper.GetParent(tile), _list))];
        }

        private static void Settle()
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    internal static IEnumerable<T> Under<T>(DependencyObject part) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(part); i++)
        {
            var child = VisualTreeHelper.GetChild(part, i);
            if (child is T found) yield return found;
            foreach (var deeper in Under<T>(child)) yield return deeper;
        }
    }

    // One program for all of them, on a thread of its own: WPF allows one Application, and it stays with its thread.
    private static readonly Lazy<(Dispatcher Thread, Tiles Tiles)> Program = new(() =>
    {
        var ready = new TaskCompletionSource<(Dispatcher, Tiles)>();
        var thread = new Thread(() =>
        {
            try
            {
                // Nothing of this computer's own: no settings, no list of programs, no network.
                string settings = Path.Combine(Path.GetTempPath(), "KillerSetup-tests-" + Guid.NewGuid().ToString("N") + ".json");
                AppDomain.CurrentDomain.DomainUnload += (_, _) => File.Delete(settings);
                AppDomain.CurrentDomain.ProcessExit += (_, _) => File.Delete(settings);
                Look.Settings.UseFile(settings);
                program::KillerSetup.Controls.MotifDiskCache.Root = null;
                MainWindow.GitHub = new NoNetwork();
                MainWindow.Installed = (_, _) => null;
                MainWindow.DotNetVersions = () => ["10.0.16"];
                MainWindow.CanElevate = () => true;
                MainWindow.IsElevated = MainWindow.NeverAsks = () => false;
                MainWindow.AiApps = () => throw new InvalidOperationException("A test never asks for the AI apps.");
                MainWindow.Work = () => throw new InvalidOperationException("A test never installs.");
                Application.ResourceAssembly = typeof(MainWindow).Assembly;
                var app = new program::KillerSetup.App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.InitializeComponent();
                program::KillerSetup.App.InitializeLook();
                ready.SetResult((Dispatcher.CurrentDispatcher, new Tiles()));
                Dispatcher.Run();
            }
            catch (Exception e) { ready.TrySetException(e); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task.GetAwaiter().GetResult();
    });

    private static void OnTiles(Action<Tiles> test) => Program.Value.Thread.Invoke(() => test(Program.Value.Tiles));

    /// <summary>For tests of the program without its tiles, such as its themes. They have to be in the same collection.</summary>
    internal static void InProgram(Action test) => OnTiles(_ => test());

    private sealed class NoNetwork : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel) => throw new HttpRequestException("A test has no network.");
    }
}
