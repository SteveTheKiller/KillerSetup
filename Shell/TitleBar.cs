using System.Windows;
using System.Windows.Shell;
using System.Windows.Threading;
using KillerFamily.Windowing;
using KillerSetup.Controls;
using KillerSetup.Services;

namespace KillerSetup.Shell;

public partial class MainWindow
{
    /// <summary>The title bar is outside ScaleHost and takes the app size by itself, with the strip that drags the window.</summary>
    private void SizeTitleBar()
    {
        double tall = TryFindResource("TitleBarHeight") is double set && set > 0 ? set : 29;
        bool classic = ThemeManager.Current == Services.Theme.SE98;
        double height = TitleBarSize.Grow(TitleBarParts, tall, _appScale, classic);
        // The buttons end where the bar does, also where whole pixels made it another height than the size alone. In 98SE
        // their size is TitleBarSize's.
        if (!classic && _appScale != 1) TitleBarParts.Resources["CaptionButtonHeight"] = height / _appScale;
        // Windows counts the strip from the foot of the edge that resizes the window.
        if (WindowChrome.GetWindowChrome(this) is { } chrome)
            chrome.CaptionHeight = Math.Max(0, WindowFrame.BorderThickness.Top + RootGrid.Margin.Top + height - chrome.ResizeBorderThickness.Top);
        if (TitleBarGrid.Height == height) return;
        TitleBarGrid.Height = height;
        // Trash Polka pins its ink to the window: a taller bar moves the surfaces under it, so they repaint.
        if (IsLoaded) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(ThemeMotif.Retune));
    }
}
