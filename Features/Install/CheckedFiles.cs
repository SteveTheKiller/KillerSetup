using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using KillerSetup.Features.Catalog;
using KillerSetup.Services;

namespace KillerSetup.Features.Install;

/// <summary>Fetches files into a folder of its own. A file is only given out when its hash is the one its list has and it
/// passes the system's own check. Any other is deleted.</summary>
public abstract class CheckedFiles : IDisposable
{
    private const long MostBytes = 400L * 1024 * 1024, MostListBytes = 16L * 1024 * 1024;
    private static readonly TimeSpan ListTime = TimeSpan.FromSeconds(30), FileTime = TimeSpan.FromMinutes(30);

    private readonly string _folder;
    private readonly HttpClient _http;
    private readonly Answer _answer;

    /// <param name="handler">Stands in for the network in tests.</param>
    protected CheckedFiles(string folder, HttpMessageHandler? handler)
    {
        _folder = folder;
        // Windows picks the newest TLS it has, because nothing here names one. The deadlines are per file.
        _http = new HttpClient(_answer = new Answer(handler ?? new HttpClientHandler())) { Timeout = Timeout.InfiniteTimeSpan };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("KillerSetup");
    }

    protected static string Release(AppJob job) => $"https://github.com/SteveTheKiller/{job.App.Name}/releases/download/{job.Tag}/";

    protected async Task<byte[]> ListAsync(string url, CancellationToken cancel)
    {
        using var text = new MemoryStream();
        await HttpDownload.CopyToAsync(_http, new Uri(url), text, ListTime, MostListBytes, cancel).ConfigureAwait(false);
        return text.ToArray();
    }

    /// <param name="hash">SHA-256 from our own releases, SHA-512 from Microsoft's list.</param>
    /// <param name="mayRun">The check of the whole file, by its path.</param>
    protected async Task<ReadyFile> FileAsync(Uri from, string name, string hash, Version version, Func<string, bool> mayRun,
        Action<long, long?>? progress, CancellationToken cancel)
    {
        // A folder for each, so no other file is beside a program when it starts.
        string folder = Path.Combine(_folder, Guid.NewGuid().ToString("N")), path = Path.Combine(folder, name);
        Directory.CreateDirectory(folder);
        try
        {
            using (var file = new CountingFile(path, bytes => progress?.Invoke(bytes, _answer.Length)))
                await HttpDownload.CopyToAsync(_http, from, file, FileTime, MostBytes, cancel).ConfigureAwait(false);
            cancel.ThrowIfCancellationRequested();
            using var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var sha256 = SHA256.Create();
            using var sha512 = SHA512.Create();
            string short256 = Hex(sha256, held);
            if (!string.Equals(hash.Length == 64 ? short256 : Hex(sha512, held), hash, StringComparison.OrdinalIgnoreCase) || !mayRun(path))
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

    protected static async Task<ReadyFile> Explained(Func<Task<ReadyFile>> fetch, CancellationToken cancel)
    {
        try { return await fetch().ConfigureAwait(false); }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { throw; }
        // A deadline passed.
        catch (OperationCanceledException error) { throw new InstallException(Problem.Download, error); }
        catch (HttpRequestException error)
        {
            throw new InstallException(GitHubReleases.Why(error) == CheckFailure.Offline ? Problem.Offline : Problem.Download, error);
        }
        // Windows' two numbers for a full disk, and Linux's one, which .NET gives as it is.
        catch (IOException error) { throw new InstallException((error.HResult & 0xffff) is 39 or 112 || error.HResult == 28 ? Problem.DiskFull : Problem.Download, error); }
        catch (Exception error) when (error is UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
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

    /// <summary>Notes how long the file is that the server is sending. Files are fetched one after another.</summary>
    private sealed class Answer(HttpMessageHandler network) : DelegatingHandler(network)
    {
        public long? Length { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Length = null;
            var answer = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            Length = answer.Content?.Headers.ContentLength;
            return answer;
        }
    }

    private sealed class CountingFile(string path, Action<long> progress) : FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)
    {
        public override async Task WriteAsync(byte[] array, int offset, int count, CancellationToken cancellationToken)
        {
            await base.WriteAsync(array, offset, count, cancellationToken).ConfigureAwait(false);
            progress(Position);
        }
    }
}
