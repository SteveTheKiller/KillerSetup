namespace KillerSetup.Features.AiApps;

/// <summary>How a change ended.</summary>
/// <param name="Failure">Why it didn't work, or why nobody could look afterwards. Null when both went well.</param>
/// <param name="Found">Where the apps stand now, as KillerMCP reads it from their settings. Null when it couldn't look, or when nobody
/// is there to see it.</param>
internal sealed record AiAppChange(AiAppsException? Failure, IReadOnlyList<AiApp>? Found);

/// <summary>The changes to the AI apps, kept as long as the window, because the user can leave the page during one and come back.</summary>
internal sealed class AiAppChanges
{
    // Never throws, and it is over only once a failure is written down below.
    private Task<AiAppChange> _last = Task.FromResult(new AiAppChange(null, null));
    private (string App, AiAppState Wanted, AiAppsException Failure)? _missed;

    /// <summary>Makes one change, and then looks where the apps stand.</summary>
    /// <param name="stays">Whether the page it began on is still up. If not, the next visit looks, and says that the change failed.</param>
    public Task<AiAppChange> ChangeAsync(IAiApps apps, string app, bool connect, Func<bool> stays) => _last = Change(apps, app, connect, stays);

    private async Task<AiAppChange> Change(IAiApps apps, string app, bool connect, Func<bool> stays)
    {
        AiAppsException? failure = null;
        IReadOnlyList<AiApp>? found = null;
        try { await apps.ChangeAsync(app, connect); }
        catch (AiAppsException error) { failure = error; }
        // That KillerMCP is done doesn't say what is in the app's settings now.
        if (stays())
            try { found = await apps.StatusAsync(); }
            catch (AiAppsException error) { failure ??= error; }
        if (failure is not null && !stays()) _missed = (app, connect ? AiAppState.Connected : AiAppState.NotConnected, failure);
        return new(failure, found);
    }

    /// <summary>Asks where the apps stand, after a change that is still going on.</summary>
    public async Task<IReadOnlyList<AiApp>> StatusAsync(IAiApps apps)
    {
        await _last;
        return await apps.StatusAsync();
    }

    /// <summary>The change that failed after the user had left the page, told once, unless the app stands where it should after all.</summary>
    public (string App, AiAppsException Failure)? Missed(IReadOnlyList<AiApp> found)
    {
        var missed = _missed;
        _missed = null;
        return missed is { } change && found.Any(app => app.Name == change.App && app.State != change.Wanted) ? (change.App, change.Failure) : null;
    }

    /// <summary>Looks whether the user has done what the app needed. It only reads.</summary>
    /// <param name="known">The app as KillerMCP last described it.</param>
    /// <returns>The app as it is now, or null when nothing is different.</returns>
    public async Task<AiApp?> CheckAsync(IAiApps apps, AiApp known) =>
        (await StatusAsync(apps)).FirstOrDefault(app => app.Name == known.Name) is { } now && now != known ? now : null;
}
