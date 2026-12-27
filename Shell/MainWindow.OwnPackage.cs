using System.Windows;
using System.Windows.Controls;
using KillerSetup.Features.Install;
using KillerSetup.Services;

namespace KillerSetup.Shell;

// The AppImage on a Linux system with a package manager. The apps are packages there, and only KillerSetup's own package can
// install them. So the Welcome page has one button that gets it, and the wizard goes on in the installed KillerSetup.
public partial class MainWindow
{
    /// <summary>Null where this copy can install the apps itself. Tests put another computer in its place.</summary>
    internal static Func<IOwnPackage?> OwnPackage { get; set; } = HostComputer.OwnPackage;

    private bool _gettingPackage;
    private string _packageText = "Str_Package_Text";
    private object[] _packageParts = [];

    private void ShowOwnPackage()
    {
        OwnPackagePart.Visibility = _ownPackage is null ? Visibility.Collapsed : Visibility.Visible;
        WelcomeNote.Visibility = _ownPackage is null ? Visibility.Visible : Visibility.Collapsed;
        OwnPackageText.Text = string.Format(LocaleManager.Loc(_packageText), _packageParts);
        OwnPackageButton.IsEnabled = !_gettingPackage;
        OwnPackageBar.Visibility = _gettingPackage ? Visibility.Visible : Visibility.Hidden;
    }

    private void SayOwnPackage(string key, params object[] parts)
    {
        (_packageText, _packageParts) = (key, parts);
        ShowOwnPackage();
    }

    private async void OwnPackage_Click(object sender, RoutedEventArgs e)
    {
        if (_ownPackage is null || _gettingPackage) return;
        _gettingPackage = true;
        (OwnPackageBar.Filled, OwnPackageBar.IsBusy) = (0, false);
        SayOwnPackage("Str_Package_Downloading");
        try
        {
            string? kept = await _ownPackage.InstallAsync(
                (bytes, of) => Dispatcher.BeginInvoke(new Action(() => OwnPackageBar.Filled = of is > 0 ? (double)bytes / of.Value : 0)),
                // Not queued, or it could come after what became of it.
                () => { OwnPackageBar.IsBusy = true; SayOwnPackage("Str_Package_Installing"); },
                _closing.Token);
            _gettingPackage = false;
            if (kept is not null) { SayOwnPackage("Str_Package_Kept", kept); return; }
            _ownPackage.Open();
            Close();
        }
        catch (OperationCanceledException) { }   // the window closed
        catch (InstallException error)
        {
            _gettingPackage = false;
            SayOwnPackage("Str_Problem_" + error.Problem);
        }
        // An error nobody expected would end the program without a word.
        catch (Exception)
        {
            _gettingPackage = false;
            SayOwnPackage("Str_Problem_" + Problem.Failed);
        }
    }
}
