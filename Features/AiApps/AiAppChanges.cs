namespace KillerSetup.Features.AiApps;

/// <summary>The changes to the AI apps, kept as long as the window, because the user can leave the page during one and come back.</summary>
internal sealed class AiAppChanges
{
    // Never throws, and it is over only once a failure is written down below.
    private Task<AiAppsException?> _last = Task.FromResult<AiAppsException?>(null);
    private (string App, AiAppState Wanted, string? Reason)? _missed;

    /// <summary>Makes one change.</summary>
    /// <param name="stays">Whether the page it began on is still up when it ends. If not, the next visit says that it failed.</param>
    /// <returns>Why it didn't work, or null.</returns>
    public Task<AiAppsException?> ChangeAsync(IAiApps apps, string app, bool connect, Func<bool> stays) => _last = Change(apps, app, connect, stays);

    private async Task<AiAppsException?> Change(IAiApps apps, string app, bool connect, Func<bool> stays)
    {
        try { await apps.ChangeAsync(app, connect); return null; }
        catch (AiAppsException error)
        {
            if (!stays()) _missed = (app, connect ? AiAppState.Connected : AiAppState.NotConnected, error.Reason);
            return error;
        }
    }

    /// <summary>Asks where the apps stand, after a change that is still going on.</summary>
    public async Task<IReadOnlyList<AiApp>> StatusAsync(IAiApps apps)
    {
        await _last;
        return await apps.StatusAsync();
    }

    /// <summary>The change that failed after the user had left the page, told once, unless the app stands where it should after all.</summary>
    public (string App, string? Reason)? Missed(IReadOnlyList<AiApp> found)
    {
        var missed = _missed;
        _missed = null;
        return missed is { } change && found.Any(app => app.Name == change.App && app.State != change.Wanted) ? (change.App, change.Reason) : null;
    }
}
