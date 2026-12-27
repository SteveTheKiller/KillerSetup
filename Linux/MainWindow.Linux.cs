// The window's own Linux half. Shell/Chrome.cs is the Windows one, which is Win32 calls.
using System.Windows.Input;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using KillerFamily.Compat;
using KillerSetup.Controls;
using KillerSetup.Services;

namespace KillerSetup.Shell;

public partial class MainWindow
{
    private void InitializeComponent()
    {
        InitializeComponent(true);
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        WindowShadow.Give(this);
        // The edges size the window, as wide as in MainWindow.xaml, whose own line for it isn't translated.
        System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome { ResizeBorderThickness = new Thickness(8) });
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.Antialias);   // gray smoothing, as the Windows programs draw
        HookEvents();
        using (var icon = Avalonia.Platform.AssetLoader.Open(new Uri("avares://KillerSetup/Assets/Apps/KillerSetup.ico"))) Icon = new WindowIcon(icon);
        TitleBarGrid.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || InChrome(e.Source as Visual)) return;
            if (e.ClickCount == 2) MaximizeBtn_Click(this, new RoutedEventArgs());
            else BeginMoveDrag(e);
        };
        // The grip changes its corner with the language, and its pointer shows that corner's diagonal.
        ResizeGripDots.Cursor = LayoutDirection.GripCursor(ResizeGripDots.FlowDirection);
        ResizeGripDots.PropertyChanged += (_, e) => { if (e.Property == FlowDirectionProperty) ResizeGripDots.Cursor = LayoutDirection.GripCursor(ResizeGripDots.FlowDirection); };
    }

    private static bool InChrome(Visual? at)
    {
        for (; at != null; at = at.GetVisualParent())
            if (at is StyledElement e && Wpf.GetInChrome(e)) return true;
        return false;
    }

    private void MainWindow_SourceInitialized(object? sender, EventArgs e)
    {
        BeforeWorkAreaFit();
        KillerFamily.Windowing.WorkAreaFit.Fit(this);
    }

    partial void BeforeWorkAreaFit();
    private void RestoreWindowPlacement() => WindowPlacement.Restore(this, ThemeManager.GetSetting);

    /// <summary>The screen without the desktop's panels, in the window's own units.</summary>
    private Size WorkArea() =>
        (Screens.ScreenFromWindow(this) ?? Screens.Primary) is { } screen ? screen.WorkingArea.ToRect(screen.Scaling).Size : new(1920, 1080);

    // Avalonia gives no field to a named column.
    private ColumnDefinition SideBarColumn => field ??= ScaleHost.ColumnDefinitions[0];

    private void MinimizeBtn_Click(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaximizeBtn_Click(object? sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void CloseBtn_Click(object? sender, RoutedEventArgs e) => Close();

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        // A saved maximized state arrives while the window is still being made.
        if (MaximizeBtn is not null) MaximizeBtn.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
    }

    private void ResizeGrip_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (WindowState != WindowState.Normal || e.Pressed == null) return;
        e.Handled = true;
        BeginResizeDrag(ResizeGripDots.FlowDirection == FlowDirection.RightToLeft ? WindowEdge.SouthWest : WindowEdge.SouthEast, e.Pressed);
    }

    private void FadeInContent() => Anim.FadeIn(RootGrid);
    private void ApplyGrainTexture() => GrainTexture.Apply(this, "GrainBrush", "TitleGrainBrush", "StatusGrainBrush");
}
