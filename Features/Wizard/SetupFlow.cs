using KillerSetup.Features.Catalog;

namespace KillerSetup.Features.Wizard;

public enum SetupPage { Welcome, ChooseApps, Working, Done }

/// <summary>Which page the wizard is on and which way it can go. It knows no window.</summary>
public sealed class SetupFlow
{
    public SetupFlow(IReadOnlyList<AppChoice> apps)
    {
        Apps = apps;
        // Someone who came for one app sees it ticked at once.
        Page = apps.Any(app => app.IsWanted) ? SetupPage.ChooseApps : SetupPage.Welcome;
        foreach (var app in apps) app.PropertyChanged += (_, _) => PassOnForEveryone();
    }

    public IReadOnlyList<AppChoice> Apps { get; }
    public IEnumerable<AppChoice> Chosen => Apps.Where(a => a.IsChosen);
    public SetupPage Page { get; private set; }

    /// <summary>There is a new app that can be for this account or for everyone.</summary>
    public bool OffersEveryone => Apps.Any(app => app.CanBeForEither);

    /// <summary>The ticked new app that is only ever for one account, so the ticked apps can't all be for everyone.</summary>
    public KillerApp? KeepsFromEveryone => Chosen.FirstOrDefault(app => app.Copies.Count == 0 && app.App.OneAccountOnly)?.App;

    private bool _wantsEveryone;

    /// <summary>New apps are for everyone on this computer. An update keeps the kind of copy that is there.</summary>
    public bool ForEveryone
    {
        get => _wantsEveryone && KeepsFromEveryone is null;
        set { _wantsEveryone = value; PassOnForEveryone(); }
    }

    private void PassOnForEveryone()
    {
        foreach (var app in Apps) app.WantForEveryone(ForEveryone);
    }

    /// <summary>There is an app to tick.</summary>
    public bool CanTickAll => Apps.Any(app => app.CanChoose);

    /// <summary>Every app that can be ticked is.</summary>
    public bool AllTicked => CanTickAll && Apps.All(app => app.IsChosen || !app.CanChoose);

    /// <summary>Ticks every app that has something to do, or none when they all are.</summary>
    public void TickAllOrNone()
    {
        bool tick = !AllTicked;
        foreach (var app in Apps) app.IsChosen = tick;
    }

    public bool CanGoBack => Page == SetupPage.ChooseApps;
    public bool CanGoNext => Page switch
    {
        SetupPage.Welcome => true,
        SetupPage.ChooseApps => Chosen.Any(),
        SetupPage.Working => _workFinished,
        _ => false,
    };
    public bool CanCancel => Page != SetupPage.Done;

    private bool _workFinished;

    /// <summary>The work for the chosen apps is over, so the Working page lets go.</summary>
    public void WorkFinished() => _workFinished = true;

    public void Next()
    {
        if (CanGoNext) Page++;
    }

    public void Back()
    {
        if (CanGoBack) Page--;
    }
}
