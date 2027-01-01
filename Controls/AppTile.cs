using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using KillerSetup.Features.Wizard;

namespace KillerSetup.Controls;

/// <summary>The checkbox of one app. It puts the app's state into words, for the tile and for a screen reader, and says
/// it again when the state or the language changes. Its look is AppTileStyle.</summary>
public sealed class AppTile : CheckBox
{
    private static readonly DependencyProperty WordsProperty = Words(nameof(WordsProperty)), AboutProperty = Words(nameof(AboutProperty));

    private static readonly DependencyPropertyKey StateTextKey = DependencyProperty.RegisterReadOnly(
        nameof(StateText), typeof(string), typeof(AppTile), new PropertyMetadata(""));
    public static readonly DependencyProperty StateTextProperty = StateTextKey.DependencyProperty;

    public string StateText => GetValue(StateTextProperty) as string ?? "";

    private static readonly DependencyPropertyKey IsRoomyKey = DependencyProperty.RegisterReadOnly(
        nameof(IsRoomy), typeof(bool), typeof(AppTile), new PropertyMetadata(false));
    public static readonly DependencyProperty IsRoomyProperty = IsRoomyKey.DependencyProperty;

    /// <summary>True in a tile large enough for the large picture, which with its margins is 112 high.</summary>
    public bool IsRoomy => GetValue(IsRoomyProperty) is true;

    private static readonly DependencyPropertyKey IsTightKey = DependencyProperty.RegisterReadOnly(
        nameof(IsTight), typeof(bool), typeof(AppTile), new PropertyMetadata(false));
    public static readonly DependencyProperty IsTightProperty = IsTightKey.DependencyProperty;

    /// <summary>True on a screen too low for the usual tiles.</summary>
    public bool IsTight => GetValue(IsTightProperty) is true;

    // The window's own rows, so they live as long as the tile does.
    private AppChoice? _app;

    private void SeeRoom() => this.SetValue(IsRoomyKey, this.ActualWidth >= 380 && this.ActualHeight >= 112);

    public AppTile()
    {
        SizeChanged += (_, _) => SeeRoom();
        DataContextChanged += (_, _) =>
        {
            if (_app is not null) _app.PropertyChanged -= Changed;
            _app = DataContext as AppChoice;
            if (_app is null) return;
            _app.PropertyChanged += Changed;
            this.SetResourceReference(AboutProperty, _app.DescriptionKey);
            Changed(_app, null);
        };
    }

    private TileWords? _texts;
    private FrameworkElement? _keepOne;

    /// <summary>How much higher the tile is so that its words keep clear of the Keep one button.</summary>
    internal double Growth => _texts?.Growth ?? 0;

    /// <summary>How much of the words' place the Keep one button takes, from its lower corner. The button stands beside the tile and
    /// not in it, so that it works while the tile doesn't.</summary>
    internal Size ButtonOver(TileWords texts)
    {
        _texts = texts;
        if (DataContext is not AppChoice { CanKeepOne: true } || VisualTreeHelper.GetParent(this) is not Panel parts) return default;
        if (_keepOne is null)
        {
            foreach (UIElement part in parts.Children)
                if (part is Button { Name: "KeepOne" } found) _keepOne = found;
            if (_keepOne is null) return default;
            // It is shown, hidden and named after the tile was measured.
            _keepOne.SizeChanged += (_, _) => _texts?.InvalidateMeasure();
        }
        _keepOne.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        if (_keepOne.DesiredSize.Width <= 0) return default;
        // The edge around the words is inside the tile, and the button's own margin runs from the tile's edge.
        var around = (VisualTreeHelper.GetParent(texts) as FrameworkElement)?.Margin ?? default;
        return new Size(Math.Max(0, _keepOne.DesiredSize.Width - _keepOne.Margin.Left - around.Right), Math.Max(0, _keepOne.DesiredSize.Height - _keepOne.Margin.Top - around.Bottom));
    }

    /// <summary>Takes on the longest words the tile can ever show, to be measured. ShowOwn ends it.</summary>
    internal void ShowLongest(bool tight)
    {
        this.SetValue(IsRoomyKey, false);
        this.SetValue(IsTightKey, tight);
        // With the button on it, it can only say that the app is there twice.
        if (DataContext is AppChoice { CanKeepOne: true }) { Say(); return; }
        const string version = "2.10.10";
        // By name, because a native build can't make an array of an enum it only knows as a type.
        string longest = Enum.GetNames(typeof(AppState)).Select(state =>
                string.Format(Services.LocaleManager.Loc("Str_State_" + state), version, version) + (state == nameof(AppState.Current) ? "  " + version : ""))
            .OrderByDescending(words => words.Length).First();
        // A current app already has its version after these words.
        int shown = DataContext is AppChoice { State: AppState.Current } app ? app.InstalledText!.Length + 1 : 0;
        this.SetValue(StateTextKey, longest[..Math.Max(0, longest.Length - shown)]);
    }

    internal void ShowOwn(bool tight)
    {
        this.SetValue(IsTightKey, tight);
        SeeRoom();
        Say();
    }

    private static DependencyProperty Words(string name) => DependencyProperty.Register(
        "Localized" + name, typeof(string), typeof(AppTile), new PropertyMetadata("", (d, _) => ((AppTile)d).Say()));

    private void Changed(object? sender, PropertyChangedEventArgs? change)
    {
        this.SetResourceReference(WordsProperty, "Str_State_" + _app!.StateWords);
        Say();
        _texts?.InvalidateMeasure();   // the Keep one button may have come or gone
    }

    private void Say()
    {
        if (DataContext is not AppChoice app) return;
        string state = string.Format(GetValue(WordsProperty) as string ?? "", app.InstalledText, app.LatestText);
        this.SetValue(StateTextKey, state);
        // The version of a current app stands beside its words, so it is read out after them.
        AutomationProperties.SetName(this, app.Name + ", " + GetValue(AboutProperty) + ", " + state
            + (app.State == AppState.Current ? ", " + app.InstalledText : ""));
    }
}
