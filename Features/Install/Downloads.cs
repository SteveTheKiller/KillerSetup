using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KillerSetup.Services;

namespace KillerSetup.Features.Install;

/// <summary>A file that was fetched and checked.</summary>
public sealed record ReadyFile(string Path, string Sha256, Version Version);

/// <summary>Fetches the files of a run into a folder of its own. A file is only given out when its hash is the one its
/// release lists and it passes PackageRules. Any other is deleted.</summary>
public sealed class Downloads : IDisposable
{
    private const string Net10Host = "builds.dotnet.microsoft.com";
    private const string Net10List = "https://" + Net10Host + "/dotnet/release-metadata/10.0/releases.json";
    private const long MostBytes = 400L * 1024 * 1024, MostListBytes = 16L * 1024 * 1024;
    private static readonly TimeSpan ListTime = TimeSpan.FromSeconds(30), FileTime = TimeSpan.FromMinutes(30);

    private readonly string _folder;
    private readonly HttpClient _http;
    private readonly Func<string, PackageFile> _read;

    /// <param name="handler">Stands in for the network in tests.</param>
    /// <param name="read">Stands in for the file's own signature and version in tests.</param>
    public Downloads(string folder, HttpMessageHandler? handler = null, Func<string, PackageFile>? read = null)
    {
        _folder = folder;
        _read = read ?? PackageFile.Read;
        // Windows picks the newest TLS it has, because nothing here names one. The deadlines are per file.
        _http = new HttpClient(handler ?? new HttpClientHandler()) { Timeout = Timeout.InfiniteTimeSpan };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("KillerSetup");
    }

    /// <param name="progress">Gets the bytes that are here so far.</param>
    public Task<ReadyFile> AppAsync(AppJob job, Action<long>? progress, CancellationToken cancel) => Explained(async () =>
    {
        string release = $"https://github.com/SteveTheKiller/{job.App.Name}/releases/download/{job.Tag}/";
        string sums = Encoding.UTF8.GetString(await ListAsync(release + "SHA256SUMS.txt", cancel).ConfigureAwait(false));
        string hash = UpdateService.ChecksumFor(sums, job.App.Installer) ?? throw new InstallException(Problem.NotVerified);
        return await FileAsync(new Uri(release + job.App.Installer), job.App.Installer, hash, job.Version,
            file => PackageRules.IsRelease(file, job.App, job.Version), progress, cancel).ConfigureAwait(false);
    }, cancel);

    /// <summary>The newest .NET 10 Desktop Runtime that Microsoft lists.</summary>
    public Task<ReadyFile> Net10Async(Action<long>? progress, CancellationToken cancel) => Explained(async () =>
    {
        var (version, url, hash) = Newest(await ListAsync(Net10List, cancel).ConfigureAwait(false));
        string name = PackageRules.Net10Name(version);
        if (!Uri.TryCreate(url, UriKind.Absolute, out var from) || from.Scheme != Uri.UriSchemeHttps || from.Host != Net10Host
            || !from.AbsolutePath.EndsWith("/" + name, StringComparison.Ordinal))
            throw new InstallException(Problem.NotVerified);
        return await FileAsync(from, name, hash, version, file => PackageRules.IsNet10(file, version), progress, cancel).ConfigureAwait(false);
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

    private async Task<byte[]> ListAsync(string url, CancellationToken cancel)
    {
        using var text = new MemoryStream();
        await HttpDownload.CopyToAsync(_http, new Uri(url), text, ListTime, MostListBytes, cancel).ConfigureAwait(false);
        return text.ToArray();
    }

    /// <param name="hash">SHA-256 from our own releases, SHA-512 from Microsoft's list.</param>
    private async Task<ReadyFile> FileAsync(Uri from, string name, string hash, Version version, Func<PackageFile, bool> mayRun,
        Action<long>? progress, CancellationToken cancel)
    {
        // A folder for each, so no other file is beside a program when it starts.
        string folder = Path.Combine(_folder, Guid.NewGuid().ToString("N")), path = Path.Combine(folder, name);
        Directory.CreateDirectory(folder);
        try
        {
            using (var file = new CountingFile(path, progress))
                await HttpDownload.CopyToAsync(_http, from, file, FileTime, MostBytes, cancel).ConfigureAwait(false);
            cancel.ThrowIfCancellationRequested();
            using var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var sha256 = SHA256.Create();
            using var sha512 = SHA512.Create();
            string short256 = Hex(sha256, held);
            if (!string.Equals(hash.Length == 64 ? short256 : Hex(sha512, held), hash, StringComparison.OrdinalIgnoreCase) || !mayRun(_read(path)))
                throw new InstallException(Problem.NotVerified);
            return new(path, short256, version);
        }
        catch
        {
            try { Directory.Delete(folder, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }

    private static string Hex(HashAlgorithm hash, Stream file)
    {
        file.Position = 0;
        return BitConverter.ToString(hash.ComputeHash(file)).Replace("-", "");
    }

    private static async Task<ReadyFile> Explained(Func<Task<ReadyFile>> fetch, CancellationToken cancel)
    {
        try { return await fetch().ConfigureAwait(false); }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { throw; }
        // A deadline passed.
        catch (OperationCanceledException error) { throw new InstallException(Problem.Download, error); }
        catch (HttpRequestException error)
        {
            throw new InstallException(error.InnerException is WebException { Response: null } ? Problem.Offline : Problem.Download, error);
        }
        catch (IOException error) { throw new InstallException((error.HResult & 0xffff) is 39 or 112 ? Problem.DiskFull : Problem.Download, error); }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new InstallException(Problem.Download, error);
        }
    }

    /// <summary>Ends every connection and removes the files.</summary>
    public void Dispose()
    {
        _http.Dispose();
        try { if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private sealed class CountingFile(string path, Action<long>? progress) : FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)
    {
        public override async Task WriteAsync(byte[] array, int offset, int count, CancellationToken cancellationToken)
        {
            await base.WriteAsync(array, offset, count, cancellationToken).ConfigureAwait(false);
            progress?.Invoke(Position);
        }
    }
}
