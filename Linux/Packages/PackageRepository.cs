using System.IO.Compression;
using System.Net;
using System.Xml;
using System.Xml.Linq;
using KillerSetup.Features.Catalog;

namespace KillerSetup.Packages;

/// <summary>The versions in the Killer Tools package repository, which is where a package manager gets them. They are only
/// shown: the package manager reads the signed lists itself and checks what it installs. GitHub is asked too, because a new
/// release is there first.</summary>
/// <param name="handler">Stands in for the network in tests.</param>
public sealed class PackageRepository(PackageKind kind, HttpMessageHandler? handler = null) : IReleases
{
    private const string Repo = "https://packages.killertools.net/";
    private const long MostBytes = 16L * 1024 * 1024;

    private readonly GitHubReleases _gitHub = new(handler);
    private readonly HttpClient _http = new(handler ?? new HttpClientHandler(), disposeHandler: handler is null)
    { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = MostBytes, DefaultRequestHeaders = { { "User-Agent", "KillerSetup" } } };
    private readonly Lock _one = new();
    private Task<IReadOnlyList<Package>>? _list;

    private sealed record Package(string Name, Version Version, long? Size);

    public async Task<ReleaseAnswer> LatestAsync(KillerApp app, CancellationToken cancel = default)
    {
        var gitHub = _gitHub.LatestAsync(app, cancel);
        Task<IReadOnlyList<Package>> reading;
        lock (_one) reading = _list is null or { IsCompleted: true, IsCompletedSuccessfully: false } ? _list = ReadAsync(cancel) : _list;
        ReleaseAnswer Failed(CheckFailure why) => new(null, null, why);
        try
        {
            string name = app.Name.ToLowerInvariant();
            // An older version stays in the list.
            var list = await reading.ConfigureAwait(false);
            var newest = list.Where(package => package.Name == name).MaxBy(package => package.Version);
            var elsewhere = (await gitHub.ConfigureAwait(false)).Version;
            if (newest is not null) return new(newest.Version, "v" + newest.Version, null, newest.Size, elsewhere == newest.Version ? null : elsewhere);
            // The list is a good one without this app, and GitHub has no package of it either.
            if (list.Count > 0 && elsewhere is null) return Failed(CheckFailure.Unreadable) with { HasNoFile = true };
            // It may be published by the time someone tries again, so that reads a new list.
            lock (_one) if (_list == reading) _list = null;
            return Failed(CheckFailure.Unreadable);
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { return Failed(CheckFailure.Offline); }
        catch (HttpRequestException error) { return Failed(GitHubReleases.Why(error)); }
        catch (Exception error) when (error is XmlException or InvalidDataException) { return Failed(CheckFailure.Unreadable); }
    }

    private async Task<IReadOnlyList<Package>> ReadAsync(CancellationToken cancel)
    {
        if (kind == PackageKind.Deb)
            return Debs(await _http.GetStringAsync(Repo + "apt/dists/stable/main/binary-amd64/Packages", cancel).ConfigureAwait(false));

        // The first list says where the second is.
        var index = XDocument.Parse(await _http.GetStringAsync(Repo + "rpm/repodata/repomd.xml", cancel).ConfigureAwait(false));
        string? place = Named(index, "data").FirstOrDefault(data => (string?)data.Attribute("type") == "primary") is { } primary
            ? (string?)Named(primary, "location").FirstOrDefault()?.Attribute("href") : null;
        if (place is null || !place.StartsWith("repodata/", StringComparison.Ordinal)) throw new InvalidDataException("The list names no packages.");
        // Read whole first, so the time and size limits count for all of it.
        byte[] packed = await _http.GetByteArrayAsync(Repo + "rpm/" + place, cancel).ConfigureAwait(false);
        await using var text = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress);
        return Rpms(await XDocument.LoadAsync(text, LoadOptions.None, cancel).ConfigureAwait(false));
    }

    private static List<Package> Debs(string list)
    {
        var packages = new List<Package>();
        foreach (string entry in list.Replace("\r", "").Split("\n\n"))
        {
            // A line that starts with a space goes on with the one before it.
            string? Field(string name) => entry.Split('\n').FirstOrDefault(line => line.StartsWith(name + ": ", StringComparison.Ordinal))?[(name.Length + 2)..];
            Add(packages, Field("Package"), Field("Version"), Field("Size"));
        }
        return packages;
    }

    private static List<Package> Rpms(XDocument list)
    {
        var packages = new List<Package>();
        foreach (var package in Named(list, "package"))
            Add(packages, Named(package, "name").FirstOrDefault()?.Value, (string?)Named(package, "version").FirstOrDefault()?.Attribute("ver"),
                (string?)Named(package, "size").FirstOrDefault()?.Attribute("package"));
        return packages;
    }

    private static void Add(List<Package> packages, string? name, string? version, string? size)
    {
        if (name is not null && Version.TryParse(version?.Split('-')[0], out var plain)) packages.Add(new(name, plain, long.TryParse(size, out long bytes) ? bytes : null));
    }

    private static IEnumerable<XElement> Named(XContainer from, string name) => from.Descendants().Where(element => element.Name.LocalName == name);
}
