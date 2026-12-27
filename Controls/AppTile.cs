using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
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

    public string StateText => (string)GetValue(StateTextProperty);

    private static readonly DependencyPropertyKey IsRoomyKey = DependencyProperty.RegisterReadOnly(
        nameof(IsRoomy), typeof(bool), typeof(AppTile), new PropertyMetadata(false));
    public static readonly DependencyProperty IsRoomyProperty = IsRoomyKey.DependencyProperty;

    /// <summary>True in a tile large enough for the large picture, which with its margins is 112 high.</summary>
    public bool IsRoomy => (bool)GetValue(IsRoomyProperty);

    private static readonly DependencyPropertyKey IsTightKey = DependencyProperty.RegisterReadOnly(
        nameof(IsTight), typeof(bool), typeof(AppTile), new PropertyMetadata(false));
    public static readonly DependencyProperty IsTightProperty = IsTightKey.DependencyProperty;

    /// <summary>True on a screen too low for the usual tiles.</summary>
    public bool IsTight => (bool)GetValue(IsTightProperty);

    protected override void OnRenderSizeChanged(SizeChangedInfo change)
    {
        base.OnRenderSizeChanged(change);
        SetValue(IsRoomyKey, ActualWidth >= 380 && ActualHeight >= 112);
    }

    /// <summary>Takes on the longest words the tile can ever show, to be measured. ShowOwn ends it.</summary>
    internal void ShowLongest(bool tight)
    {
        SetValue(IsRoomyKey, false);
        SetValue(IsTightKey, tight);
        const string version = "2.10.10";
        string longest = Enum.GetValues(typeof(AppState)).Cast<AppState>().Select(state =>
                string.Format(Services.LocaleManager.Loc("Str_State_" + state), version, version) + (state == AppState.Current ? "  " + version : ""))
            .OrderByDescending(words => words.Length).First();
        // A current app already has its version after these words.
        int shown = DataContext is AppChoice { State: AppState.Current } app ? app.InstalledText!.Length + 1 : 0;
        SetValue(StateTextKey, longest[..Math.Max(0, longest.Length - shown)]);
    }

    internal void ShowOwn(bool tight)
    {
        SetValue(IsTightKey, tight);
        SetValue(IsRoomyKey, ActualWidth >= 380 && ActualHeight >= 112);
        Say();
    }

    public AppTile() => DataContextChanged += (_, change) =>
    {
        if (change.OldValue is AppChoice old) PropertyChangedEventManager.RemoveHandler(old, Changed, "");
        if (change.NewValue is not AppChoice app) return;
        PropertyChangedEventManager.AddHandler(app, Changed, "");
        SetResourceReference(AboutProperty, app.DescriptionKey);
        Changed(app, null);
    };

    private static DependencyProperty Words(string name) => DependencyProperty.Register(
        "Localized" + name, typeof(string), typeof(AppTile), new PropertyMetadata("", (d, _) => ((AppTile)d).Say()));

    private void Changed(object? sender, PropertyChangedEventArgs? change)
    {
        SetResourceReference(WordsProperty, "Str_State_" + ((AppChoice)DataContext).State);
        Say();
    }

    private void Say()
    {
        if (DataContext is not AppChoice app) return;
        string state = string.Format((string?)GetValue(WordsProperty) ?? "", app.InstalledText, app.LatestText);
        SetValue(StateTextKey, state);
        // The version of a current app stands beside its words, so it is read out after them.
        AutomationProperties.SetName(this, app.Name + ", " + GetValue(AboutProperty) + ", " + state
            + (app.State == AppState.Current ? ", " + app.InstalledText : ""));
    }
}
