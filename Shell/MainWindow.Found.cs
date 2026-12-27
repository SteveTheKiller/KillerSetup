using System.Windows;
using System.Windows.Controls;
using KillerSetup.Features.Catalog;
using KillerSetup.Features.Wizard;
using KillerSetup.Services;

namespace KillerSetup.Shell;

/// <summary>One line of the Welcome page: an app that is on this computer, or .NET 10.</summary>
public sealed record FoundRow(string App, string Name, string Text, bool IsCurrent, bool HasUpdate);

// The Welcome page says what is on this computer, in the words of the Choose apps page.
public partial class MainWindow
{
    private IReadOnlyList<FoundRow>? _found;

    private void ShowFound()
    {
        if (_flow.Page != SetupPage.Welcome || FoundHere.In(_flow.Apps, DotNet.Has10(DotNetVersions())) is not { } here) return;
        List<FoundRow> rows = [.. here.Apps.Select(app => new FoundRow(app.Name, app.Name,
            string.Format(LocaleManager.Loc("Str_State_" + app.StateWords), app.InstalledText, app.LatestText) + (app.State == AppState.Current ? "\u2002" + app.InstalledText : ""),
            app.State == AppState.Current, app.State == AppState.Update))];
        if (here.HasNet10 is { } net10)
            rows.Add(new("", BidiText.LeftToRight(".NET 10")!, LocaleManager.Loc(net10 ? "Str_Run_Done" : "Str_State_NewUnknown"), net10, false));
        if (_found?.SequenceEqual(rows) != true) FoundList.ItemsSource = _found = rows;
        if (AllIcons.Children.Count == 0)
            foreach (var app in _flow.Apps) AllIcons.Children.Add(new Controls.AppPicture { App = app.Name, Width = 48, Height = 48, Margin = new Thickness(0, 0, 14, 8) });
        NoneFound.Visibility = here.Apps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        // Without an app's line above it, .NET 10 starts at the edge and leaves no room for a picture.
        FoundList.Margin = new Thickness(here.Apps.Count == 0 ? -42 : 0, 0, 0, 0);
        FoundPart.Visibility = Visibility.Visible;
    }
}
