using System.Windows;
using System.Windows.Threading;
using KillerFamily.Windowing;
using KillerSetup.Controls;

namespace KillerSetup.Shell;

public partial class MainWindow
{
    /// <summary>The footer is outside ScaleHost and takes the app size by itself. 24 is its height at 100%.</summary>
    private void SizeFooter()
    {
        double tall = TitleBarSize.Footer(24, _appScale, FooterParts, FooterGrip);
        var row = RootGrid.RowDefinitions[2];
        if (row.Height.Value == tall) return;
        row.Height = new GridLength(tall);
        // Trash Polka pins its ink to the window: a taller footer moves the surfaces over it, so they repaint.
        if (IsLoaded) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(ThemeMotif.Retune));
    }
}
