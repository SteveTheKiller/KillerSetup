using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using KillerSetup.Features.Catalog;
using KillerSetup.Features.Install;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>Fetching the files of a run: only what the release names, whole, and with the right words on it.</summary>
public sealed class DownloadsTests : IDisposable
{
    private const string Net10Url = "https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/10.0.16/windowsdesktop-runtime-10.0.16-win-x64.exe";
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "KillerSetup.Tests-" + Guid.NewGuid().ToString("N"));
    private readonly byte[] _program = Encoding.ASCII.GetBytes(new string('k', 200_000));
    private readonly AppJob _job = new(new KillerApp("KillerNotes", "KillerNotes.exe", "text"), new Version(2, 0, 1), "v2.0.1", Everyone: false);
    private PackageFile _says = new(true, "CN=Open Source Developer Stephen Riley, C=US", "KillerNotes.exe", new Version(2, 0, 1, 0));

    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true); }

    private static string Hex(HashAlgorithm hash, byte[] data) { using (hash) return BitConverter.ToString(hash.ComputeHash(data)).Replace("-", "").ToLowerInvariant(); }

    private Downloads Files(FakeGitHub web) => new(_folder, web, _ => _says);

    private FakeGitHub Release(string? sums = null) => new(asked => asked.RequestUri!.AbsoluteUri switch
    {
        "https://github.com/SteveTheKiller/KillerNotes/releases/download/v2.0.1/SHA256SUMS.txt" =>
            new(HttpStatusCode.OK) { Content = new StringContent(sums ?? Hex(SHA256.Create(), _program) + "  KillerNotes.exe\n") },
        "https://github.com/SteveTheKiller/KillerNotes/releases/download/v2.0.1/KillerNotes.exe" =>
            new(HttpStatusCode.OK) { Content = new ByteArrayContent(_program) },
        _ => new(HttpStatusCode.NotFound),
    });

    private async Task<Problem> Fails(FakeGitHub web) =>
        (await Assert.ThrowsAsync<InstallException>(() => Files(web).AppAsync(_job, null, default))).Problem;

    private void NothingIsLeft() => Assert.Empty(Directory.Exists(_folder) ? Directory.GetFiles(_folder, "*", SearchOption.AllDirectories) : []);

    [Fact]
    public async Task An_app_comes_from_its_own_release_and_reports_how_far_it_is()
    {
        var seen = new List<long>();

        var file = await Files(Release()).AppAsync(_job, (bytes, of) => { seen.Add(bytes); Assert.Equal(_program.Length, of); }, default);

        Assert.Equal(_program, File.ReadAllBytes(file.Path));
        Assert.Equal("KillerNotes.exe", Path.GetFileName(file.Path));
        Assert.Equal(Hex(SHA256.Create(), _program), file.Sha256, ignoreCase: true);
        Assert.Equal(_program.Length, seen[^1]);
        Assert.Equal(seen.OrderBy(bytes => bytes), seen);
    }

    [Fact]
    public async Task A_file_that_is_not_the_one_the_release_lists_is_thrown_away()
    {
        Assert.Equal(Problem.NotVerified, await Fails(Release(sums: new string('0', 64) + "  KillerNotes.exe")));
        NothingIsLeft();
    }

    [Fact]
    public async Task Without_a_checksum_nothing_is_fetched()
    {
        var web = Release(sums: new string('0', 64) + "  KillerNotes-Portable.exe");

        Assert.Equal(Problem.NotVerified, await Fails(web));

        Assert.Single(web.Asked);
    }

    [Fact]
    public async Task A_whole_file_with_the_wrong_signature_is_thrown_away()
    {
        _says = _says with { Signed = false };

        Assert.Equal(Problem.NotVerified, await Fails(Release()));
        NothingIsLeft();
    }

    [Fact]
    public async Task No_network_and_a_missing_file_are_told_apart()
    {
        Assert.Equal(Problem.Offline, await Fails(new(_ => throw new HttpRequestException("", new WebException("", WebExceptionStatus.NameResolutionFailure)))));
        Assert.Equal(Problem.Download, await Fails(new(_ => new(HttpStatusCode.NotFound))));
    }

    [Fact]
    public async Task Cancel_stops_it_and_leaves_no_file()
    {
        using var cancel = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Files(Release()).AppAsync(_job, (_, _) => cancel.Cancel(), cancel.Token));

        NothingIsLeft();
    }

    private FakeGitHub Microsoft(string url = Net10Url, string? hash = null) => new(asked => asked.RequestUri!.AbsoluteUri switch
    {
        "https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json" => new(HttpStatusCode.OK)
        {
            Content = new StringContent($$"""
                {"channel-version":"10.0","latest-runtime":"10.0.16","releases":[
                  {"release-version":"10.0.116","windowsdesktop":null},
                  {"release-version":"10.0.16","windowsdesktop":{"version":"10.0.16","files":[
                    {"name":"windowsdesktop-runtime-win-x86.exe","rid":"win-x86","url":"https://builds.dotnet.microsoft.com/x86.exe","hash":"00"},
                    {"name":"windowsdesktop-runtime-win-x64.zip","rid":"win-x64","url":"https://builds.dotnet.microsoft.com/x64.zip","hash":"00"},
                    {"name":"windowsdesktop-runtime-win-x64.exe","rid":"win-x64","url":"{{url}}","hash":"{{hash ?? Hex(SHA512.Create(), _program)}}"}] } },
                  {"release-version":"10.0.15","windowsdesktop":{"version":"10.0.15","files":[] } } ] }
                """),
        },
        Net10Url => new(HttpStatusCode.OK) { Content = new ByteArrayContent(_program) },
        _ => new(HttpStatusCode.NotFound),
    });

    [Fact]
    public async Task NET_10_is_the_newest_one_Microsoft_lists()
    {
        _says = new(true, "CN=.NET, O=Microsoft Corporation, C=US", "windowsdesktop-runtime-10.0.16-win-x64.exe", new Version(10, 0, 16, 50000));

        var file = await Files(Microsoft()).Net10Async(null, default);

        Assert.Equal(new Version(10, 0, 16), file.Version);
        Assert.Equal("windowsdesktop-runtime-10.0.16-win-x64.exe", Path.GetFileName(file.Path));
        Assert.Equal(Hex(SHA256.Create(), _program), file.Sha256, ignoreCase: true);
    }

    [Theory]
    [InlineData("https://example.com/windowsdesktop-runtime-10.0.16-win-x64.exe", null)]
    [InlineData("http://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/10.0.16/windowsdesktop-runtime-10.0.16-win-x64.exe", null)]
    [InlineData(Net10Url, "00")]
    public async Task NET_10_from_another_place_or_with_another_hash_is_refused(string url, string? hash)
    {
        _says = new(true, "CN=.NET, O=Microsoft Corporation, C=US", "windowsdesktop-runtime-10.0.16-win-x64.exe", new Version(10, 0, 16, 50000));

        var error = await Assert.ThrowsAsync<InstallException>(() => Files(Microsoft(url, hash)).Net10Async(null, default));

        Assert.Equal(Problem.NotVerified, error.Problem);
        NothingIsLeft();
    }
}
