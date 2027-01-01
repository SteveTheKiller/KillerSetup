using System.Windows;
using System.Windows.Controls;
using KillerFamily.Windowing;
using KillerSetup.Controls;
using KillerSetup.Services;

namespace KillerSetup.Shell;

// The window never gets smaller than every app's tile needs, with the heading, the buttons and a full box beside them.
// The size is measured from the page itself, with the longest words each tile can show, so it follows the language, the
// theme, the app size and the number of apps. On a low screen a wider window has room for all of them, because the
// descriptions then take one line. Then come tighter tiles and margins beside a narrower box. The list scrolls only when that isn't enough either.
public partial class MainWindow
{
    private const double NarrowestWindow = 860, WiderBy = 20, WideSideBar = 232, NarrowSideBar = 172;

    /// <summary>Stands in for the screen in tests.</summary>
    internal static Size? ScreenForTests { get; set; }

    /// <summary>What it took to show every app, for tests.</summary>
    internal string RoomFound { get; private set; } = "";

    private void InitRoomForAllApps()
    {
        ThemeManager.ThemeChanged += MakeRoom;
        LocaleManager.LocaleChanged += MakeRoom;
        DpiChanged += (_, _) => MakeRoom();
        SystemParameters.StaticPropertyChanged += ContrastChanged;
        Closed += (_, _) =>
        {
            ThemeManager.ThemeChanged -= MakeRoom;
            LocaleManager.LocaleChanged -= MakeRoom;
            SystemParameters.StaticPropertyChanged -= ContrastChanged;
        };
    }

    /// <summary>A contrast theme has a lower title bar. It changes no theme of ours, and its colors and letters reach the page
    /// in the background, so the sizes are taken after that.</summary>
    private void ContrastChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SystemParameters.HighContrast)) return;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(MakeRoom));
    }

    partial void BeforeWorkAreaFit()
    {
        // The display's scale is known by now.
        SizeTitleBar();
        SizeFooter();
        FindRoom();
    }

    /// <summary>The app size is about to change, and the room is looked for once it has.</summary>
    partial void ApplyAppScaleTo(double scale, ref bool handled)
    {
        // The .NET logo may not get smaller than 50 pixels, so it doesn't shrink with a small app size.
        Resources["DotNetLogoSize"] = Math.Ceiling(50 / Math.Min(1, scale));
        MakeRoom();
    }

    private int _keepOnes;

    /// <summary>A tile can be higher with the Keep one button on it, which comes once this computer and GitHub were asked.</summary>
    private void RoomForKeepOne()
    {
        if (_checking) return;
        int before = _keepOnes;
        _keepOnes = _flow.Apps.Count(app => app.CanKeepOne);
        if (_keepOnes > before) MakeRoom();
    }

    private void MakeRoom()
    {
        SizeTitleBar();
        SizeFooter();
        if (!IsLoaded) return;
        // After the new theme, words or size have reached the page.
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
        {
            FindRoom();
            WorkAreaFit.Fit(this, keepMargin: false);
        }));
    }

    private void FindRoom()
    {
        var screen = ScreenForTests ?? WorkArea();
        var tiles = AppTiles();
        // The rows of a run, of the AI apps and of what is on this computer scroll, so they have no say.
        var pages = new UIElement[] { WelcomePage, ChoosePage, AiAppsPage, RunPage, FoundPart };
        var shown = pages.Select(page => page.Visibility).ToArray();
        var note = CheckNote.Visibility;
        foreach (var page in pages) page.Visibility = page == RunPage || page == FoundPart || page == AiAppsPage ?Visibility.Collapsed : Visibility.Visible;

        (double Width, double Height)? room = null;
        foreach (bool tight in new[] { false, true })
        {
            foreach (var tile in tiles) tile.ShowLongest(tight);
            Box.IsTight = tight;
            SideBarColumn.Width = new GridLength(tight ? NarrowSideBar : WideSideBar);
            PageArea.Margin = new Thickness(8, tight ? 10 : 20, 8, 8);
            PageButtons.Margin = new Thickness(0, tight ? 6 : 12, 0, 0);
            room = NarrowestThatFits(screen);
            if (room is not null) { RoomFound = tight ? "tight" : "full"; break; }
        }
        if (room is null) RoomFound = "scrolls";

        bool tightTiles = RoomFound != "full";
        foreach (var tile in tiles) tile.ShowOwn(tightTiles);
        for (int i = 0; i < pages.Length; i++) pages[i].Visibility = shown[i];
        ShowNote(note == Visibility.Visible);
        Remeasure(RootGrid);

        (MinWidth, MinHeight) = room ?? (Math.Floor(screen.Width), Math.Floor(screen.Height));
    }

    /// <summary>The narrowest window that is no higher than the screen, or null when even one as wide as the screen is. A
    /// wider page is never higher, so the steps between are halved instead of tried one by one: each try measures it all.</summary>
    private (double Width, double Height)? NarrowestThatFits(Size screen)
    {
        double narrowest = Math.Min(NarrowestWindow, screen.Width);
        double WidthAt(int step) => Math.Min(narrowest + step * WiderBy, screen.Width);

        double height = HeightAt(narrowest);
        if (height <= screen.Height) return (narrowest, height);
        int tooNarrow = 0, fits = (int)Math.Ceiling((screen.Width - narrowest) / WiderBy);
        if (fits == 0) return null;
        height = HeightAt(WidthAt(fits));
        if (height > screen.Height) return null;
        while (fits - tooNarrow > 1)
        {
            int middle = (fits + tooNarrow) / 2;
            double tried = HeightAt(WidthAt(middle));
            if (tried <= screen.Height) (fits, height) = (middle, tried);
            else tooNarrow = middle;
        }
        return (WidthAt(fits), height);
    }

    /// <summary>How high the window has to be at a width: with the page's own words, and with the longest thing the check
    /// can say in their place.</summary>
    private double HeightAt(double width)
    {
        double Tall()
        {
            Remeasure(RootGrid);
            RootGrid.Measure(new Size(width, double.PositiveInfinity));
            // One pixel short brings the scroll bar, which takes width from the tiles. So there is a little to spare for
            // the rounding at an app size or a screen scale that isn't whole.
            return Math.Ceiling(RootGrid.DesiredSize.Height) + 4;
        }
        ShowNote(false);
        double height = Tall();
        ShowNote(true);
        string longest = Enum.GetNames(typeof(Features.Catalog.CheckFailure)).Select(why => "Str_Check_" + why)
            .OrderByDescending(key => LocaleManager.Loc(key).Length).First();
        CheckNoteText.SetResourceReference(TextBlock.TextProperty, longest);
        height = Math.Max(height, Tall());
        if (_failure is { } own) CheckNoteText.SetResourceReference(TextBlock.TextProperty, "Str_Check_" + own);
        return height;
    }

    /// <summary>A measure passes over every part that hasn't asked for one, and a change deep inside asks only for itself.</summary>
    private static void Remeasure(DependencyObject part)
    {
        if (part is UIElement element) element.InvalidateMeasure();
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(part); i++)
            Remeasure(System.Windows.Media.VisualTreeHelper.GetChild(part, i));
    }

    /// <summary>Why the latest versions are missing takes the place of the page's own words, which are about ticking.</summary>
    private void ShowNote(bool visible)
    {
        CheckNote.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        ChooseText.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
    }

    private List<AppTile> AppTiles()
    {
        // The rows are made when the list is measured for the first time.
        var shown = ChoosePage.Visibility;
        ChoosePage.Visibility = Visibility.Visible;
        RootGrid.Measure(new Size(NarrowestWindow, double.PositiveInfinity));
        var tiles = new List<AppTile>();
        void Look(DependencyObject under)
        {
            for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(under); i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(under, i);
                if (child is AppTile tile) tiles.Add(tile); else Look(child);
            }
        }
        Look(AppList);
        ChoosePage.Visibility = shown;
        return tiles;
    }
}
