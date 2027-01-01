using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using KillerSetup.Controls;
using KillerSetup.Features.Wizard;
using KillerSetup.Services;

namespace KillerSetup;

public partial class App : Application
{
    /// <summary>The look on a first start, as on Windows.</summary>
    internal const Theme DefaultTheme = Theme.Light;
    internal const Accent DefaultAccent = Accent.Green;

    /// <summary>Whether the windows are Wayland's own. Set once at startup.</summary>
    internal static bool OnWayland { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        InitializeLook();
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) desktop.MainWindow = new Shell.MainWindow();
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Theme, language, reading direction and the family's control behavior, before any window.</summary>
    private void InitializeLook()
    {
        TileState.Follow();
        LayoutDirection.Install();
        AppMark.Art = KillerFamily.Controls.WordmarkArt.Own;
        DialogChrome.IconUri = new Uri("pack://application:,,,/Assets/Apps/KillerSetup.ico");
        ThemeManager.SetDefaults(DefaultTheme, DefaultAccent, DefaultAccent, DefaultAccent, DefaultAccent);
        ThemeManager.GetSetting = Settings.Get;
        ThemeManager.SetSetting = Settings.Set;
        ThemeManager.AppTokens = AppTokens.Add;
        ThemeManager.AppDerivedTokens += AppTokens.Derive;
        ThemeManager.Initialize();
        FollowThemeVariant();
        ThemeManager.ThemeChanged += FollowThemeVariant;
        KillerFamily.Compat.TreeExtensions.TrackInput();
        KillerFamily.Compat.SelectedText.Track();   // a closed list shows its choice in the new language
        if (OnWayland) { KillerFamily.Accessibility.ScreenReader.StartOnWayland(); KillerFamily.Compat.WaylandPointer.Start(); }
        TextInputMenu.Register();
        KillerFamily.Controls.WheelNotch.Register();   // the wheel moves every view as far as on Windows
        // A tooltip sits inside a margin that holds its shadow, so it moves back by that margin.
        ToolTip.HorizontalOffsetProperty.OverrideDefaultValue<Control>(-8);
        ToolTip.VerticalOffsetProperty.OverrideDefaultValue<Control>(14);
        ContentControl.ContentProperty.Changed.AddClassHandler<ToolTip>((tip, _) => KillerFamily.Layout.TooltipTextConverter.SetWrapContent(tip, true));
        KillerFamily.Accessibility.AccessibleControls.Initialize();
        KillerFamily.Theming.AccentShadow.Initialize();
        ThemeManager.ThemeChanged += KillerFamily.Theming.AccentShadow.Refresh;
        Resources.MergedDictionaries.Add(System.Windows.ResourceDictionary.Load("Controls/Controls.xaml"));
        Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary { Source = new Uri("pack://application:,,,/Strings/en-US.xaml") });
        LocaleManager.Initialize();
        FilmGrain.Initialize();
        GrainTexture.Publish();
        // Linux desktops give no contrast palette, so while the desktop asks for high contrast the window shows Black with
        // no grain and saves neither, and goes back to the saved theme the moment it stops asking.
        KillerFamily.Accessibility.DesktopContrast.Changed += () =>
        {
            System.Windows.SystemParameters.Changed(nameof(System.Windows.SystemParameters.HighContrast));
            ThemeManager.StandIn(KillerFamily.Accessibility.DesktopContrast.High ? Theme.Black : null);
        };
        KillerFamily.Accessibility.DesktopContrast.Watch();
        CursorTheme.PlaceTips();
    }

    private void FollowThemeVariant() =>
        RequestedThemeVariant = ThemeManager.Current is Theme.SE98 or Theme.Light ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark;
}

internal static class Program
{
    /// <summary>The program's own fonts, and the Windows faces the themes name as their closest faces here. One that is
    /// installed keeps its name: the system also picks it for scripts the own faces lack.</summary>
    internal static FontManagerOptions Fonts
    {
        get
        {
            const string own = "avares://KillerSetup/Fonts/#";
            var faces = new Dictionary<string, FontFamily> { ["Segoe MDL2 Assets"] = new(own + "Killer Icons"), ["Marlett"] = new(own + "Killer Icons") };
            var installed = SkiaSharp.SKFontManager.Default.GetFontFamilies().ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var (name, face) in new[]
            {
                ("Segoe UI", own + "Killer Sans UI"), ("Microsoft Sans Serif", "Liberation Sans"),
                ("Consolas", "Liberation Mono"), ("Courier New", "Liberation Mono"),
            })
                if (!installed.Contains(name)) faces[name] = new(face);
            return new() { DefaultFamilyName = own + "Killer Sans UI", FontFamilyMappings = faces };
        }
    }

    [System.Runtime.InteropServices.DllImport("libc.so.6", EntryPoint = "dlopen")]
    private static extern nint OpenLibrary(string path, int flags);

    /// <summary>Ties the text shaper that ships with the program to its own code. FreeType 2.14 loads the system's HarfBuzz for the
    /// whole process while fontconfig reads a font that isn't in its cache yet. A shaper still looking for its functions after that
    /// finds the system's, and the program crashes.</summary>
    private static void BindTextShaper()
    {
        const int now = 2;
        try { OpenLibrary(Path.Combine(AppContext.BaseDirectory, "libHarfBuzzSharp.so"), now); }
        catch (EntryPointNotFoundException) { }   // a C library from before 2.34, older than any FreeType that does this
    }

    /// <summary>What WPF does by itself and the shared files count on. Set once, before the app is built.</summary>
    internal static void Defaults()
    {
        // WPF lets a button draw outside its own box; Avalonia cuts it off there.
        Visual.ClipToBoundsProperty.OverrideDefaultValue<Avalonia.Controls.Button>(false);
        // WPF registers pack: addresses; the shared files name their theme files and fonts with them.
        if (!UriParser.IsKnownScheme("pack")) UriParser.Register(new GenericUriParser(GenericUriParserOptions.GenericAuthority), "pack", -1);
    }

    private static int Command(string[] args)
    {
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, press) => { press.Cancel = true; stop.Cancel(); };
        var here = new Features.Catalog.Computer(HasNet10: true, HostComputer.CanElevate());
        return Features.CommandLine.SetupCommands.RunAsync(args, new("killersetup", AppInfo.Version ?? "", HostComputer.Apps, HostComputer.Installed,
            HostComputer.Releases(null), here, HostComputer.HasRights(), HostComputer.Work), Console.Out, Console.Error, stop.Token).GetAwaiter().GetResult();
    }

    [STAThread]
    public static int Main(string[] args)
    {
        if (Features.CommandLine.SetupCommands.IsCommand(args, "--lang-file", "--x11", "--app")) return Command(args);

        // Translator test mode, as in every Killer app: --lang-file <path> shows that translation over English.
        int file = Array.IndexOf(args, "--lang-file");
        if (file >= 0 && file + 1 < args.Length) LocaleManager.ExternalFile = Path.GetFullPath(args[file + 1]);

        if (OperatingSystem.IsLinux()) BindTextShaper();   // before anything looks for a font
        Defaults();
        var app = AppBuilder.Configure<App>().UsePlatformDetect().With(Fonts).LogToTrace(Avalonia.Logging.LogEventLevel.Warning);
        System.Diagnostics.Trace.Listeners.Add(new System.Diagnostics.TextWriterTraceListener(Console.Error));
        App.OnWayland = OperatingSystem.IsLinux() && Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is { Length: > 0 } && !args.Contains("--x11");
#pragma warning disable AVALONIA_WAYLAND_FORCE_CSD   // Avalonia may still rename it. A build with a newer Avalonia says so.
        if (OperatingSystem.IsLinux())
            app = App.OnWayland
                ? app.With(new WaylandPlatformOptions { GlProfiles = [], ForceDrawnDecorations = true, AppId = "KillerSetup" }).UseWayland()
                : app.With(new X11PlatformOptions { RenderingMode = [X11RenderingMode.Software] });
#pragma warning restore AVALONIA_WAYLAND_FORCE_CSD
        return app.StartWithClassicDesktopLifetime(args);
    }
}
