using System.Net.Http;
using System.Text;
using System.Text.Json;
using KillerSetup.Services;

namespace KillerSetup.Features.Install;

/// <summary>The files of a run on Windows. Each has to pass PackageRules too.</summary>
public sealed class Downloads : CheckedFiles
{
    private const string Net10Host = "builds.dotnet.microsoft.com";
    private const string Net10List = "https://" + Net10Host + "/dotnet/release-metadata/10.0/releases.json";

    private readonly Func<string, PackageFile> _read;

    /// <param name="handler">Stands in for the network in tests.</param>
    /// <param name="read">Stands in for the file's own signature and version in tests.</param>
    public Downloads(string folder, HttpMessageHandler? handler = null, Func<string, PackageFile>? read = null) : base(folder, handler) =>
        _read = read ?? PackageFile.Read;

    /// <param name="progress">Gets the bytes that are here so far, and how many there will be when the server says so.</param>
    public Task<ReadyFile> AppAsync(AppJob job, Action<long, long?>? progress, CancellationToken cancel) => Explained(async () =>
    {
        string sums = Encoding.UTF8.GetString(await ListAsync(Release(job) + "SHA256SUMS.txt", cancel).ConfigureAwait(false));
        string hash = UpdateService.ChecksumFor(sums, job.App.Installer) ?? throw new InstallException(Problem.NotVerified);
        return await FileAsync(new Uri(Release(job) + job.App.Installer), job.App.Installer, hash, job.Version,
            path => PackageRules.IsRelease(_read(path), job.App, job.Version), progress, cancel).ConfigureAwait(false);
    }, cancel);

    /// <summary>The newest .NET 10 Desktop Runtime that Microsoft lists.</summary>
    public Task<ReadyFile> Net10Async(Action<long, long?>? progress, CancellationToken cancel) => Explained(async () =>
    {
        var (version, url, hash) = Newest(await ListAsync(Net10List, cancel).ConfigureAwait(false));
        string name = PackageRules.Net10Name(version);
        if (!Uri.TryCreate(url, UriKind.Absolute, out var from) || from.Scheme != Uri.UriSchemeHttps || from.Host != Net10Host
            || !from.AbsolutePath.EndsWith("/" + name, StringComparison.Ordinal))
            throw new InstallException(Problem.NotVerified);
        return await FileAsync(from, name, hash, version, path => PackageRules.IsNet10(_read(path), version), progress, cancel).ConfigureAwait(false);
    }, cancel);

    private static (Version Version, string Url, string Hash) Newest(byte[] list)
    {
        using var document = JsonDocument.Parse(list);
        string? latest = document.RootElement.GetProperty("latest-runtime").GetString();
        // Some releases carry only a new SDK and no desktop runtime.
        var desktop = document.RootElement.GetProperty("releases").EnumerateArray()
            .Select(release => release.TryGetProperty("windowsdesktop", out var part) ? part : default)
            .First(part => part.ValueKind == JsonValueKind.Object && part.GetProperty("version").GetString() == latest);
        var file = desktop.GetProperty("files").EnumerateArray()
            .First(item => item.GetProperty("name").GetString() == "windowsdesktop-runtime-win-x64.exe");
        return (Version.Parse(latest!), file.GetProperty("url").GetString()!, file.GetProperty("hash").GetString()!);
    }
}
