using System.Windows;
using System.Windows.Controls;
using KillerSetup.Features.AiApps;
using KillerSetup.Features.Wizard;
using KillerSetup.Services;

namespace KillerSetup.Shell;

// The AI apps page, from the button on KillerMCP's tile. It belongs to the Choose apps step, and Back returns to the tiles.
public partial class MainWindow
{
    /// <summary>KillerMCP's own program. Tests put another one in its place, because the real one changes real settings.</summary>
    internal static Func<IAiApps> AiApps { get; set; } = HostComputer.AiApps;

    private IAiApps? _aiApps;
    private IReadOnlyList<AiAppRow> _aiRows = [];
    private Button? _aiOpener;
    private bool _aiNoAnswer;

    /// <summary>The page is up in place of the tiles.</summary>
    private bool ShowsAiApps => _aiApps is not null && _flow.Page == SetupPage.ChooseApps;

    private async void AiApps_Click(object sender, RoutedEventArgs e)
    {
        var apps = _aiApps = AiApps();
        (_aiOpener, _aiNoAnswer) = ((Button)sender, false);
        AiAppList.ItemsSource = _aiRows = [];
        ShowPage();
        FocusLater(BackButton);
        try
        {
            var found = await apps.StatusAsync();
            if (_aiApps != apps) return;   // the user went back, and may have come here again
            AiAppList.ItemsSource = _aiRows = [.. found.Select(app => new AiAppRow(app))];
        }
        catch (AiAppsException) when (_aiApps == apps) { _aiNoAnswer = true; }
        catch (AiAppsException) { return; }
        ShowPage();
    }

    private void LeaveAiApps()
    {
        _aiApps = null;
        ShowPage();
        if (_aiOpener is { } opener) FocusLater(opener);
    }

    private void ShowAiApps()
    {
        AiAppsPage.Visibility = ShowsAiApps ? Visibility.Visible : Visibility.Collapsed;
        if (!ShowsAiApps) return;
        // Only Back is left. A Next that is hidden and still on would start the install on Enter.
        ChoosePage.Visibility = NextButton.Visibility = CancelButton.Visibility = Visibility.Collapsed;
        NextButton.IsEnabled = false;
        EveryoneBox.Visibility = Visibility.Hidden;
        AiAppsStatus.Text = LocaleManager.Loc(_aiNoAnswer ? "Str_Ai_NoAnswer" : "Str_Ai_Looking");
        AiAppsStatus.Visibility = _aiRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var row in _aiRows) row.Say();
    }

    private void AiApp_Click(object sender, RoutedEventArgs e)
    {
        var row = (AiAppRow)((Button)sender).DataContext!;
        if (row.State == AiAppState.NeedsAttention) row.ShowDetails();
        else ChangeAiApp((Button)sender, row, connect: row.State == AiAppState.NotConnected);
    }

    private void RetryAiApp_Click(object sender, RoutedEventArgs e) => ChangeAiApp((Button)sender, (AiAppRow)((Button)sender).DataContext!, connect: true);

    /// <summary>One change at a time, because KillerMCP writes the apps' settings.</summary>
    private async void ChangeAiApp(Button pressed, AiAppRow row, bool connect)
    {
        if (_aiApps is not { } apps || !AiAppList.IsEnabled) return;
        AiAppList.IsEnabled = false;
        try
        {
            await apps.ChangeAsync(row.Name, connect);
            row.Now(connect ? AiAppState.Connected : AiAppState.NotConnected);
        }
        catch (AiAppsException error) { row.Failed(error.Reason); }
        finally { AiAppList.IsEnabled = true; }
        // The pressed button lost the keyboard while it was off, and another one may stand there now.
        object? parts = pressed.Parent;
        while (parts is FrameworkElement and not Grid) parts = ((FrameworkElement)parts).Parent;
        if (ShowsAiApps && parts is Grid line) FocusLater([.. line.Children.OfType<Button>()]);
    }

    /// <summary>Gives the keyboard to the first of them that shows, once the page has its new look.</summary>
    private void FocusLater(params Button[] buttons) => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,
        new Action(() => buttons.FirstOrDefault(button => button.IsVisible)?.Focus()));
}
