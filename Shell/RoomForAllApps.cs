using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using KillerFamily.Windowing;
using KillerSetup.Controls;
using KillerSetup.Services;

namespace KillerSetup.Shell;

// The window never gets smaller than every app's tile needs, with the heading, the buttons and a full box beside them.
// The size is measured from the page itself, with the longest words each tile can show, so it follows the language, the
// theme, the app size and the number of apps. On a low screen a wider window has room for all of them, because the
// descriptions then take one line. Then come tighter tiles beside a narrower box. The list scrolls only when that isn't enough either.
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
        var zoom = DependencyPropertyDescriptor.FromProperty(LayoutTransformProperty, typeof(FrameworkElement));
        EventHandler zoomed = (_, _) => MakeRoom();
        zoom.AddValueChanged(ScaleHost, zoomed);
        Closed += (_, _) =>
        {
            ThemeManager.ThemeChanged -= MakeRoom;
            LocaleManager.LocaleChanged -= MakeRoom;
            zoom.RemoveValueChanged(ScaleHost, zoomed);
        };
    }

    partial void BeforeWorkAreaFit() => FindRoom();

    private void MakeRoom()
    {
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
        // The rows of a run scroll, so their page has no say.
        var pages = new UIElement[] { WelcomePage, ChoosePage, RunPage };
        var shown = pages.Select(page => page.Visibility).ToArray();
        var note = CheckNote.Visibility;
        foreach (var page in pages) page.Visibility = page == RunPage ? Visibility.Collapsed : Visibility.Visible;

        (double Width, double Height)? room = null;
        foreach (bool tight in new[] { false, true })
        {
            foreach (var tile in tiles) tile.ShowLongest(tight);
            Box.IsTight = tight;
            SideBarColumn.Width = new GridLength(tight ? NarrowSideBar : WideSideBar);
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
        CheckNoteText.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, longest);
        height = Math.Max(height, Tall());
        if (_failure is { } own) CheckNoteText.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Check_" + own);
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
        ChoosePage.Visibility = _flow.Page == Features.Wizard.SetupPage.ChooseApps ? Visibility.Visible : Visibility.Collapsed;
        return tiles;
    }

    /// <summary>The part of the window's screen that the taskbar leaves free, in the window's own units.</summary>
    private Size WorkArea()
    {
        var fallback = new Size(SystemParameters.WorkArea.Width, SystemParameters.WorkArea.Height);
        // Before it is shown, a centered window goes to the screen with the pointer on it.
        IntPtr screen = !IsLoaded && WindowStartupLocation == WindowStartupLocation.CenterScreen && GetCursorPos(out POINT pointer)
            ? MonitorFromPoint(pointer, MONITOR_DEFAULTTONEAREST)
            : MonitorFromWindow(new WindowInteropHelper(this).Handle, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (screen == IntPtr.Zero || !GetMonitorInfo(screen, ref info)) return fallback;
        if (GetDpiForMonitor(screen, 0, out uint dpi, out _) != 0 || dpi == 0) return fallback;
        return new Size((info.rcWork.right - info.rcWork.left) * 96.0 / dpi, (info.rcWork.bottom - info.rcWork.top) * 96.0 / dpi);
    }

    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr screen, int kind, out uint x, out uint y);
}
