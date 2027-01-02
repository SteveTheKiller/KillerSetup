using System.Windows;
using KillerSetup.Services;

namespace KillerSetup;

public partial class App : Application
{
    /// <summary>The look on a first start. Both stay the user's choice in the theme menu.</summary>
    internal const Theme DefaultTheme = Theme.Light;
    internal const Accent DefaultAccent = Accent.Green;

    static App()
    {
        KillerFamily.Controls.SelectedWords.DrawOverSelection();
        Controls.SharpEdges.Install();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // The motif cache builder is a windowless child of this program, so it comes before everything else.
        // Nobody would end one that a hung graphics driver keeps from drawing, so it tries that out first.
        if (e.Args.Length > 0 && e.Args[0] == Controls.ThemeMotif.CacheBuilderArgument) KillerFamily.Shell.DrawingGuard.TryOut();
        if (Controls.ThemeMotif.TryRunCacheBuilder(e.Args, AppInfo.DisplayName) is int builderExit)
        {
            Shutdown(builderExit);
            return;
        }

        // Translator test mode, as in every Killer app: --lang-file <path> shows that translation over English.
        int langArg = Array.IndexOf(e.Args, "--lang-file");
        if (langArg >= 0 && langArg + 1 < e.Args.Length)
            LocaleManager.ExternalFile = System.IO.Path.GetFullPath(e.Args[langArg + 1]);

        // The first drawing. A start that a hung graphics driver keeps from it ends and is tried once more without the graphics
        // card (Shell/DrawingGuard.cs).
        KillerFamily.Shell.DrawingGuard.Watch(e.Args, Program.WindowSwitches);

        InitializeLook();
        var main = new Shell.MainWindow();
        MainWindow = main;
        main.Show();
    }

    /// <summary>Theme, language, reading direction and the family's control behavior, before any window.</summary>
    internal static void InitializeLook()
    {
        // Render on the CPU so the window is not black over console-session screen sharing.
        System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;

        // The check marks beside what is installed or done: words' color when Windows' high contrast is on.
        KillerFamily.Accessibility.HighContrastResources.Add(KillerFamily.Accessibility.ContrastColor.WindowText, "OkBrush",
            "TileHoverMutedBrush", "TileTickedTextBrush", "TileTickedMutedBrush", "TileTickedBoxEdgeBrush");
        KillerFamily.Accessibility.HighContrastResources.Add(KillerFamily.Accessibility.ContrastColor.Highlight, "TileTickedBoxBrush");
        KillerFamily.Accessibility.HighContrastResources.Add(KillerFamily.Accessibility.ContrastColor.HighlightText, "TileTickedCheckBrush");

        Controls.AppMark.Art = KillerFamily.Controls.WordmarkArt.Own;
        Controls.DialogChrome.IconUri = new Uri("pack://application:,,,/Assets/Apps/KillerSetup.ico");
        ThemeManager.SetDefaults(DefaultTheme, DefaultAccent, DefaultAccent, DefaultAccent, DefaultAccent);
        ThemeManager.GetSetting = Settings.Get;
        ThemeManager.SetSetting = Settings.Set;
        ThemeManager.AppTokens = AppTokens.Add;
        ThemeManager.AppDerivedTokens += AppTokens.Derive;
        ThemeManager.Initialize();
        LocaleManager.Initialize();
        LayoutDirection.Install();
        FilmGrain.Initialize();
        KillerFamily.Accessibility.AccessibleControls.Initialize();
        KillerFamily.Theming.AccentShadow.Initialize();
        ThemeManager.ThemeChanged += KillerFamily.Theming.AccentShadow.Refresh;
        Controls.ContextMenuFlip.Register();
        Controls.TextInputMenu.Register();
        KillerFamily.Controls.WheelScroll.Register();
    }
}
