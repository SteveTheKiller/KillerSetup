using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using KillerSetup.Features.Catalog;
using KillerSetup.Features.Install;
using KillerSetup.Features.Wizard;
using KillerSetup.Services;

namespace KillerSetup.Shell;

/// <summary>The wizard's window. Which page shows and which buttons work is SetupFlow's answer, never this file's.</summary>
public partial class MainWindow : Window
{
    /// <summary>Stands in for GitHub in tests. Null is the network.</summary>
    internal static System.Net.Http.HttpMessageHandler? GitHub { get; set; }

    /// <summary>What the system lists as installed: an app's version, for everyone or for this account. Tests put another
    /// computer in its place, and so with the .NET versions and the account's rights.</summary>
    internal static Func<string, bool, string?> Installed { get; set; } = HostComputer.Installed;
    internal static Func<IReadOnlyList<string>> DotNetVersions { get; set; } = HostComputer.DotNetVersions;
    internal static Func<bool> CanElevate { get; set; } = HostComputer.CanElevate;
    internal static Func<bool> NeverAsks { get; set; } = HostComputer.NeverAsks;

    internal static Func<bool> IsElevated { get; set; } = HostComputer.IsElevated;

    private static Computer ThisComputer() => new(DotNet.Has10(DotNetVersions()), CanElevate(), NeverAsks(), IsElevated(), HostComputer.IsForSomeoneElse());

    /// <summary>The apps KillerSetup was started for, ticked when the window opens.</summary>
    internal static IReadOnlyList<KillerApp> Wanted { get; set; } = [];

    private readonly IOwnPackage? _ownPackage;
    private readonly SetupFlow _flow;
    private readonly IReleases _releases = HostComputer.Releases(GitHub);
    private readonly CancellationTokenSource _closing = new();
    private bool _checking;
    private CheckFailure? _failure;
    private Controls.LanguageMenu _languageMenu = null!;

    public MainWindow()
    {
        _ownPackage = OwnPackage();
        // While it needs its own package, the Welcome page is where it starts and stays.
        _flow = new([.. HostComputer.Apps.Select(app => new AppChoice(app) { IsWanted = _ownPackage is null && Wanted.Any(wanted => wanted.Name == app.Name) })]);
        InitializeComponent();
        Controls.DialogChrome.SetTitleIcon(PlainTitleIcon);

        RestoreWindowPlacement();
        SourceInitialized += MainWindow_SourceInitialized;
        ApplyGrainTexture();
        Loaded += (_, _) => FadeInContent();
        InitAppScale();
        InitThemePicker();
        _themePicker.HasFileIcons = false;
        _languageMenu = new Controls.LanguageMenu(LangMenu, LangButton, ContentPane, ShowPage);
        _about = new Features.About.AboutController(this);
        KillerFamily.Shell.QuitShortcut.Attach(this, Close);
        FooterCell.VersionText.Text = "v" + AppInfo.Version;
        KillerFamily.Controls.FooterLink.AddClickHandler(FooterCell.VersionText, VersionLabel_Click);
        new KillerFamily.Accessibility.OverlayFocus(this).Track(ShortcutsOverlay, AboutOverlay);

        // The step's name is read off its tab, so Trash Polka's artwork is fainter there than on the page.
        foreach (var tab in new[] { WelcomeTab, ChooseTab, WorkingTab, DoneTab }) FaintInk(tab);

        AppList.ItemsSource = _flow.Apps;
        foreach (var app in _flow.Apps) app.PropertyChanged += (_, _) => { if (!_tickingAll) ShowPage(); RoomForKeepOne(); };
        ThemeManager.ThemeChanged += ShowPage;   // the mark on the current step is the theme's
        Closed += (_, _) =>
        {
            ThemeManager.ThemeChanged -= ShowPage;
            _closing.Cancel();
        };
        Box.Net10Missing = !DotNet.Has10(DotNetVersions());
        Box.NeverAsks = NeverAsks() || IsElevated();
        InitRoomForAllApps();
        ShowPage();
        Loaded += (_, _) => CheckVersions();
    }

    private static void FaintInk(Panel parts)
    {
        foreach (UIElement part in parts.Children)
            if (part is Panel inner) FaintInk(inner);
            else Controls.ThemeMotif.SetScreen(part, true);
    }

    /// <summary>Looks up what is installed and what is newest. It starts with the window, because the Welcome page says it
    /// too, and again on the Choose apps page for what had no answer.</summary>
    private async void CheckVersions()
    {
        if (_checking || _flow.Apps.All(app => app.IsAnswered)) return;
        _checking = true;
        ShowNote(false);
        try
        {
            _failure = await AppCheck.RunAsync(_flow.Apps, Installed, _releases, ThisComputer(), _closing.Token);
            if (_failure is null) return;
            CheckNoteText.SetResourceReference(TextBlock.TextProperty, "Str_Check_" + _failure);
            ShowNote(true);
        }
        catch (OperationCanceledException) { }   // the window closed
        finally
        {
            _checking = false;
            RoomForKeepOne();
        }
    }

    private void TryAgain_Click(object sender, RoutedEventArgs e) => CheckVersions();

    private void KeepOne_Click(object sender, RoutedEventArgs e) => (((FrameworkElement)sender).DataContext as AppChoice)?.KeepOne();

    private bool _tickingAll;

    /// <summary>All ticks change together, so the box gets them in one go and drops them in one after another.</summary>
    private void TickAll_Click(object sender, RoutedEventArgs e)
    {
        _tickingAll = true;
        try { _flow.TickAllOrNone(); }
        finally { _tickingAll = false; }
        ShowPage();
    }

    private void Everyone_Click(object sender, RoutedEventArgs e)
    {
        _flow.ForEveryone = EveryoneBox.IsChecked == true;
        ShowPage();
    }

    private bool _sawApps;

    private void ShowPage()
    {
        (UIElement Page, TextBlock Step, TextBlock Check, Controls.SideTabFace Tab, KillerFamily.Theming.MarkerBack Stroke, string Name)[] pages =
            [(WelcomePage, WelcomeStep, WelcomeCheck, WelcomeTab, WelcomeStroke, "Welcome"), (ChoosePage, ChooseStep, ChooseCheck, ChooseTab, ChooseStroke, "Choose"),
             (RunPage, WorkingStep, WorkingCheck, WorkingTab, WorkingStroke, "Working"), (RunPage, DoneStep, DoneCheck, DoneTab, DoneStroke, "Done")];
        // The current step is the open tab of the page, in every theme, and a marker stroke fills it everywhere but in 98SE.
        bool raised = TryFindResource("RetroTabJoinVisibility") is Visibility.Visible;
        for (int i = 0; i < pages.Length; i++)
        {
            bool here = i == (int)_flow.Page, over = i < (int)_flow.Page;
            pages[i].Step.Text = i + 1 + "\u2002" + LocaleManager.Loc("Str_Step_" + pages[i].Name);
            // It keeps its place, so nothing moves when a step is over.
            pages[i].Check.Visibility = over ? Visibility.Visible : Visibility.Hidden;
            pages[i].Page.Visibility = pages[i].Page == pages[(int)_flow.Page].Page ? Visibility.Visible : Visibility.Collapsed;
            // Each step has a stroke of its own, which stays the same in every language.
            pages[i].Stroke.Words = pages[i].Name;
            pages[i].Stroke.Visibility = here ? Visibility.Visible : Visibility.Collapsed;
            Controls.SideTabFace.SetIsOpen(pages[i].Tab, here);
            pages[i].Tab.Visibility = here ? Visibility.Visible : Visibility.Collapsed;
            // Over the page's left line, which is two pixels in 98SE.
            pages[i].Tab.Margin = new Thickness(0, 0, raised ? -2 : -1, 0);
            pages[i].Step.SetResourceReference(TextBlock.ForegroundProperty, here ? "TabMarkerTextBrush" : over ? "TextBrush" : "MutedTextBrush");
        }
        ShowFound();
        // The updates that are ticked for the user drop into the box where they can see the ticks.
        _sawApps |= _flow.Page != SetupPage.Welcome;
        if (_run is null) Box.Show(_sawApps ? [.. _flow.Chosen] : [], canTick: _sawApps && _flow.Apps.Any(app => app.CanChoose));
        else ShowRun();
        bool done = _flow.Page == SetupPage.Done;
        BackButton.IsEnabled = _flow.CanGoBack;
        NextButton.IsEnabled = _flow.CanGoNext && _ownPackage is null || done;
        ShowOwnPackage();
        NextButton.Content = LocaleManager.Loc(done ? "Str_Setup_Close" : _flow.Page == SetupPage.ChooseApps ? "Str_Setup_Install" : "Str_Setup_Next");
        TickAllButton.IsEnabled = _flow.CanTickAll;
        TickAllButton.Content = LocaleManager.Loc(_flow.AllTicked ? "Str_Choose_Clear" : "Str_Choose_All");
        var not = _flow.KeepsFromEveryone;
        EveryoneBox.Visibility = _flow.Page == SetupPage.ChooseApps && _flow.OffersEveryone ? Visibility.Visible : Visibility.Hidden;
        EveryoneBox.IsEnabled = not is null;
        EveryoneBox.IsChecked = _flow.ForEveryone;
        NotEveryoneText.Text = string.Format(LocaleManager.Loc("Str_Choose_NotEveryone"), (not ?? _flow.Apps[0].App).Name);
        NotEveryoneText.Visibility = not is null ? Visibility.Hidden : Visibility.Visible;
        EveryoneText.Visibility = not is null ? Visibility.Visible : Visibility.Hidden;
        AutomationProperties.SetName(EveryoneBox, not is null ? EveryoneText.Text : NotEveryoneText.Text);
        CancelButton.Visibility = _flow.CanCancel ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.IsEnabled = !_stopping;
        NextButton.Visibility = Visibility.Visible;
        ShowAiApps();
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
        if (ShowsAiApps) { LeaveAiApps(); return; }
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
        if (AboutOverlay.IsVisible || ShortcutsOverlay.IsVisible) return;
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.A && _flow.Page == SetupPage.ChooseApps && !ShowsAiApps && _flow.CanTickAll)
        {
            TickAll_Click(this, e);
            e.Handled = true;
            return;
        }
        if (Keyboard.Modifiers != ModifierKeys.Alt) return;
        if (e.SystemKey == Key.Right && NextButton.IsEnabled && _flow.Page != SetupPage.Done) Next_Click(this, e);
        else if (e.SystemKey == Key.Left && BackButton.IsEnabled) Back_Click(this, e);
        else return;
        e.Handled = true;
    }
}
