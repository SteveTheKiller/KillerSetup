using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace KillerSetup.Features.Catalog;

public enum CheckFailure { Offline, Refused, Unreadable }

/// <summary>What was said about an app: its latest version, that release's tag and the installer's size in bytes, or
/// why there is none. The size is missing when only the release page answered.</summary>
/// <param name="OnGitHub">GitHub's version, when a package repository answered and has another one.</param>
/// <param name="HasNoFile">The answer came and is good, and the installer isn't among the files.</param>
public sealed record ReleaseAnswer(Version? Version, string? Tag, CheckFailure? Failure, long? Size = null, Version? OnGitHub = null, bool HasNoFile = false);

/// <summary>Where the apps come from on this computer.</summary>
public interface IReleases
{
    Task<ReleaseAnswer> LatestAsync(KillerApp app, CancellationToken cancel = default);
}

/// <summary>Reads each app's latest release from GitHub, the way the apps' own update check does. It only reads.</summary>
public sealed class GitHubReleases : IReleases
{
    private const string Owner = "SteveTheKiller";
    private readonly HttpClient _http;

    /// <param name="handler">Stands in for the network in tests.</param>
    public GitHubReleases(HttpMessageHandler? handler = null)
    {
        // A redirect is the second door's answer, so it is read and not followed.
        _http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(10),
            MaxResponseContentBufferSize = 1024 * 1024,
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("KillerSetup");
    }

    public async Task<ReleaseAnswer> LatestAsync(KillerApp app, CancellationToken cancel = default)
    {
        try
        {
            using var answer = await _http.GetAsync($"https://api.github.com/repos/{Owner}/{app.Name}/releases/latest", cancel).ConfigureAwait(false);
            if (answer.IsSuccessStatusCode)
                return Read(await answer.Content.ReadAsStringAsync().ConfigureAwait(false), app.Installer);

            // GitHub answers 60 of these an hour for a whole network. The release page has no such limit, and the
            // address it leads to names the latest release.
            string releases = $"https://github.com/{Owner}/{app.Name}/releases/";
            using var page = await _http.GetAsync(releases + "latest", HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
            string leads = page.Headers.Location?.OriginalString ?? "", release = releases + "tag/";
            if (leads.StartsWith(release, StringComparison.OrdinalIgnoreCase))
            {
                var named = Named(leads[release.Length..]);
                if (named.Tag is null || app.WithoutFile is null) return named;
                // It names no files, and this app may have none for this system. A file that is there leads on to its download.
                using var file = await _http.GetAsync(releases + "download/" + named.Tag + "/" + app.Installer, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
                return file.StatusCode == HttpStatusCode.NotFound ? NoFile : named;
            }
            return Failed(answer.StatusCode is HttpStatusCode.Forbidden or (HttpStatusCode)429
                ? CheckFailure.Refused : CheckFailure.Unreadable);
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { return Failed(CheckFailure.Offline); }
        catch (HttpRequestException error) { return Failed(Why(error)); }
        catch (JsonException) { return Failed(CheckFailure.Unreadable); }
    }

    /// <summary>The network's own error is inside, and has no answer in it when none came. On Windows it is the first kind,
    /// on Linux one of the others.</summary>
    internal static CheckFailure Why(HttpRequestException error) =>
        error.InnerException is WebException { Response: null } or System.Net.Sockets.SocketException or System.IO.IOException
            ? CheckFailure.Offline : CheckFailure.Unreadable;

    private static ReleaseAnswer Read(string json, string installer)
    {
        using var document = JsonDocument.Parse(json);
        var release = document.RootElement;
        if (release.ValueKind != JsonValueKind.Object || Is(release, "draft") || Is(release, "prerelease")
            || Text(release, "tag_name") is not { } tag
            || !release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array
            || Named(tag) is not { Version: not null } named)
            return Failed(CheckFailure.Unreadable);
        if (assets.EnumerateArray().FirstOrDefault(asset => Text(asset, "name") == installer) is not { ValueKind: JsonValueKind.Object } file) return NoFile;
        return named with { Size = file.TryGetProperty("size", out var size) && size.TryGetInt64(out long bytes) && bytes > 0 ? bytes : null };
    }

    private static bool Is(JsonElement release, string name) =>
        release.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static string? Text(JsonElement owner, string name) =>
        owner.ValueKind == JsonValueKind.Object && owner.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    private static ReleaseAnswer Named(string tag) =>
        ReleaseTag.IsMatch(tag) && Version.TryParse(tag.TrimStart('v'), out var version)
            ? new(version, tag, null) : Failed(CheckFailure.Unreadable);

    private static ReleaseAnswer Failed(CheckFailure why) => new(null, null, why);
    private static ReleaseAnswer NoFile => Failed(CheckFailure.Unreadable) with { HasNoFile = true };

    private static readonly Regex ReleaseTag = new(@"^v?[0-9]+\.[0-9]+\.[0-9]+\z");
}
