using KillerSetup.Features.Catalog;

namespace KillerSetup.Features.Wizard;

/// <summary>Fills the rows: what is installed first, because that needs no network, then the latest releases.</summary>
public static class AppCheck
{
    /// <summary>Returns why some rows have no latest version, or null when every row has one. A second run asks only
    /// for the rows that are still missing it.</summary>
    public static async Task<CheckFailure?> RunAsync(IReadOnlyList<AppChoice> rows, Func<string, bool, string?> displayVersion,
        IReleases releases, Computer? computer = null, CancellationToken cancel = default)
    {
        var missing = rows.Where(row => !row.IsAnswered).ToList();
        // A Linux system is asked by starting a program for each, which can take a while on a slow disk. The window goes on.
        foreach (var row in missing) row.Found(await Task.Run(() => InstalledCopies.Find(row.Name, displayVersion), cancel), computer);

        CheckFailure? failure = null;
        async Task Ask(AppChoice row)
        {
            // Back on the caller's thread for the row, because the window is bound to it.
            var answer = await releases.LatestAsync(row.App, cancel);
            row.Answered(answer);
            if (!row.IsAnswered) failure ??= answer.Failure;
        }
        await Task.WhenAll(missing.Select(Ask));
        return failure;
    }
}
