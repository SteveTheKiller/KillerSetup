namespace KillerSetup.Features.Wizard;

public enum SetupPage { Welcome, ChooseApps, Working, Done }

/// <summary>Which page the wizard is on and which way it can go. It knows no window.</summary>
public sealed class SetupFlow(IReadOnlyList<AppChoice> apps)
{
    public IReadOnlyList<AppChoice> Apps { get; } = apps;
    public IEnumerable<AppChoice> Chosen => Apps.Where(a => a.IsChosen);
    public SetupPage Page { get; private set; } = SetupPage.Welcome;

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
