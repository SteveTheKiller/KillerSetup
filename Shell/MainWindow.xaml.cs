using System.Windows;
using System.Windows.Input;
using KillerSetup.Features.Catalog;
using KillerSetup.Features.Wizard;
using KillerSetup.Services;

namespace KillerSetup.Shell;

/// <summary>The wizard's window. Which page shows and which buttons work is SetupFlow's answer, never this file's.</summary>
public partial class MainWindow : Window
{
    /// <summary>Stands in for GitHub in tests. Null is the network.</summary>
    internal static System.Net.Http.HttpMessageHandler? GitHub { get; set; }

    /// <summary>What Windows lists as installed: an app's version, for everyone or for this account. Tests put another
    /// computer in its place, and so with the .NET versions and the account's rights.</summary>
    internal static Func<string, bool, string?> Installed { get; set; } = UninstallEntries.DisplayVersion;
    internal static Func<IReadOnlyList<string>> DotNetVersions { get; set; } = InstalledDotNet.DesktopVersions;
    internal static Func<bool> CanElevate { get; set; } = AccountRights.IsAdministratorAccount;

    private static Computer ThisComputer() => new(DotNet.Has10(DotNetVersions()), CanElevate());

    /// <summary>The app KillerSetup was started for, ticked when the window opens.</summary>
    internal static KillerApp? Wanted { get; set; }

    private readonly SetupFlow _flow = new([.. KillerApps.All.Select(app => new AppChoice(app) { IsWanted = app == Wanted })]);
    private readonly GitHubReleases _releases = new(GitHub);
    private readonly CancellationTokenSource _closing = new();
    private bool _checking;
    private CheckFailure? _failure;
    private Controls.LanguageMenu _languageMenu = null!;

    public MainWindow()
    {
        InitializeComponent();

        RestoreWindowPlacement();
        SourceInitialized += MainWindow_SourceInitialized;
        ApplyGrainTexture();
        Loaded += (_, _) => FadeInContent();
        InitAppScale();
        InitThemePicker();
        _languageMenu = new Controls.LanguageMenu(LangMenu, LangButton, ContentPane, ShowPage);
        _about = new Features.About.AboutController(this);
        KillerFamily.Shell.QuitShortcut.Attach(this, Close);
        FooterCell.VersionText.Text = "v" + AppInfo.Version;
        KillerFamily.Controls.FooterLink.AddClickHandler(FooterCell.VersionText, VersionLabel_Click);
        new KillerFamily.Accessibility.OverlayFocus(this).Track(ShortcutsOverlay, AboutOverlay);

        AppList.ItemsSource = _flow.Apps;
        foreach (var app in _flow.Apps) app.PropertyChanged += (_, _) => ShowPage();
        Closed += (_, _) => _closing.Cancel();
        Box.Net10Missing = !DotNet.Has10(DotNetVersions());
        InitRoomForAllApps();
        ShowPage();
        if (_flow.Page == SetupPage.ChooseApps) Loaded += (_, _) => CheckVersions();
    }

    /// <summary>Looks up what is installed and what is newest. It starts on the Choose apps page and never before it,
    /// so opening the program on the Welcome page asks GitHub nothing.</summary>
    private async void CheckVersions()
    {
        if (_checking || _flow.Apps.All(app => app.Latest is not null)) return;
        _checking = true;
        ShowNote(false);
        try
        {
            _failure = await AppCheck.RunAsync(_flow.Apps, Installed, _releases, ThisComputer(), _closing.Token);
            if (_failure is null) return;
            CheckNoteText.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Str_Check_" + _failure);
            ShowNote(true);
        }
        catch (OperationCanceledException) { }   // the window closed
        finally { _checking = false; }
    }

    private void TryAgain_Click(object sender, RoutedEventArgs e) => CheckVersions();

    private void ShowPage()
    {
        (UIElement Page, FrameworkElement Step)[] pages =
            [(WelcomePage, WelcomeStep), (ChoosePage, ChooseStep), (RunPage, WorkingStep), (RunPage, DoneStep)];
        for (int i = 0; i < pages.Length; i++)
        {
            bool here = i == (int)_flow.Page;
            pages[i].Page.Visibility = pages[i].Page == pages[(int)_flow.Page].Page ? Visibility.Visible : Visibility.Collapsed;
            KillerFamily.Theming.Marker.SetEnabled(pages[i].Step, here);
            pages[i].Step.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, here ? "TextBrush" : "MutedTextBrush");
        }
        if (_run is null) Box.Show([.. _flow.Chosen], canTick: _flow.Apps.Any(app => app.CanChoose));
        else ShowRun();
        bool done = _flow.Page == SetupPage.Done;
        BackButton.IsEnabled = _flow.CanGoBack;
        NextButton.IsEnabled = _flow.CanGoNext || done;
        NextButton.Content = LocaleManager.Loc(done ? "Str_Setup_Close" : _flow.Page == SetupPage.ChooseApps ? "Str_Setup_Install" : "Str_Setup_Next");
        CancelButton.Visibility = _flow.CanCancel ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.IsEnabled = !_stopping;
        StatusText.Text = _flow.Page switch
        {
            SetupPage.ChooseApps => string.Format(LocaleManager.Loc("Str_Setup_ChosenCount"), _flow.Chosen.Count(), _flow.Apps.Count),
            SetupPage.Working when _stopping => LocaleManager.Loc("Str_Run_Stopping"),
            SetupPage.Working when _run is { } run =>
                string.Format(LocaleManager.Loc("Str_Run_Count"), run.Steps.Count(step => step.IsOver), run.Steps.Count),
            _ => LocaleManager.Loc("Str_Status_Ready"),
        };
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_flow.Page == SetupPage.Done) { Close(); return; }
        _flow.Next();
        if (_flow.Page == SetupPage.Working) { StartRun(); return; }
        ShowPage();
        if (_flow.Page == SetupPage.ChooseApps) CheckVersions();
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        _flow.Back();
        ShowPage();
    }

    /// <summary>During a run it ends the run, and the Done page says what became of each app.</summary>
    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        if (IsRunning) StopRun(); else Close();
    }

    private void LangButton_Click(object sender, RoutedEventArgs e) => _languageMenu.Open();
    private void AboutButton_Click(object sender, RoutedEventArgs e) => ShowAboutOverlay();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (HandleFilmGrainKey(e) || HandleShortcutsKey(e)) return;
        if (Keyboard.Modifiers != ModifierKeys.Alt || AboutOverlay.IsVisible || ShortcutsOverlay.IsVisible) return;
        if (e.SystemKey == Key.Right && NextButton.IsEnabled && _flow.Page != SetupPage.Done) Next_Click(this, e);
        else if (e.SystemKey == Key.Left && BackButton.IsEnabled) Back_Click(this, e);
        else return;
        e.Handled = true;
    }
}
