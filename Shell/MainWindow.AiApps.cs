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

    /// <summary>The clipboard and the editor for a settings file. Tests put others in their place too.</summary>
    internal static Action<string> CopyText { get; set; } = HostComputer.CopyText;
    internal static Func<string, Task<bool>> OpenSettings { get; set; } = HostComputer.OpenSettings;

    private IAiApps? _aiApps;
    private IReadOnlyList<AiAppRow> _aiRows = [];
    private Button? _aiOpener;
    private AiAppsException? _aiFailure;
    private readonly AiAppChanges _aiChanges = new();

    /// <summary>The page is up in place of the tiles.</summary>
    private bool ShowsAiApps => _aiApps is not null && _flow.Page == SetupPage.ChooseApps;

    private async void AiApps_Click(object sender, RoutedEventArgs e)
    {
        var apps = _aiApps = AiApps();
        (_aiOpener, _aiFailure) = ((Button)sender, null);
        AiAppList.ItemsSource = _aiRows = [];
        ShowPage();
        FocusLater(BackButton);
        try
        {
            var found = await _aiChanges.StatusAsync(apps);
            if (_aiApps != apps) return;   // the user went back, and may have come here again
            AiAppList.ItemsSource = _aiRows = [.. found.Select(app => new AiAppRow(app))];
            if (_aiChanges.Missed(found) is { } missed) _aiRows.First(row => row.Name == missed.App).Failed(missed.Failure, missed.Connect);
        }
        catch (AiAppsException error) when (_aiApps == apps) { _aiFailure = error; }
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
        AiAppsStatus.Text = _aiFailure is null ? LocaleManager.Loc("Str_Ai_Looking") : AiAppRow.Said(_aiFailure.Reason);
        AiAppsStatus.Visibility = _aiRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var row in _aiRows) row.Say();
    }

    private void AiApp_Click(object sender, RoutedEventArgs e)
    {
        var row = (AiAppRow)((Button)sender).DataContext!;
        if (row.OpensDetails) row.ShowDetails();
        else ChangeAiApp((Button)sender, row, row.Connects);
    }

    private void CopyAiEntry_Click(object sender, RoutedEventArgs e)
    {
        var row = (AiAppRow)((Button)sender).DataContext!;
        if (row.Entry is not { } entry) return;
        try
        {
            CopyText(entry);
            row.Tell("Str_Ai_Copied");
        }
        // Another program can hold the clipboard longer than Windows waits.
        catch (System.Runtime.InteropServices.ExternalException) { row.Tell("Str_Ai_NotCopied"); }
    }

    private async void OpenAiSettings_Click(object sender, RoutedEventArgs e)
    {
        var row = (AiAppRow)((Button)sender).DataContext!;
        if (row.Settings is { } settings) row.Tell(await OpenSettings(settings) ? null : "Str_Ai_NotOpened");
    }

    private void RetryAiApp_Click(object sender, RoutedEventArgs e) => ChangeAiApp((Button)sender, (AiAppRow)((Button)sender).DataContext!, connect: true);

    /// <summary>One change at a time, because KillerMCP writes the apps' settings.</summary>
    private async void ChangeAiApp(Button pressed, AiAppRow row, bool connect)
    {
        if (_aiApps is not { } apps || !AiAppList.IsEnabled) return;
        AiAppList.IsEnabled = false;
        AiAppsException? failure;
        try { failure = await _aiChanges.ChangeAsync(apps, row.Name, connect, stays: () => _aiApps == apps); }
        finally { AiAppList.IsEnabled = true; }
        if (_aiApps != apps) return;   // the user left, and the next visit asks again
        if (failure is null) row.Now(connect ? AiAppState.Connected : AiAppState.NotConnected);
        else row.Failed(failure, connect);
        // The pressed button lost the keyboard while it was off, and another one may stand there now.
        object? parts = pressed.Parent;
        while (parts is FrameworkElement and not Grid) parts = ((FrameworkElement)parts).Parent;
        if (ShowsAiApps && parts is Grid line) FocusLater([.. line.Children.OfType<Button>()]);
    }

    /// <summary>Gives the keyboard to the first of them that shows, once the page has its new look.</summary>
    private void FocusLater(params Button[] buttons) => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,
        new Action(() => buttons.FirstOrDefault(button => button.IsVisible)?.Focus()));
}
