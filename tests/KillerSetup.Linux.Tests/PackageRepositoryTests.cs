using System.IO.Compression;
using System.Net;
using System.Text;
using KillerSetup.Features.Catalog;
using KillerSetup.Features.Wizard;
using KillerSetup.Packages;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>Which version the package repository has, read from the lists it publishes. Old versions stay in them.</summary>
public class PackageRepositoryTests
{
    private const string Repo = "https://packages.killertools.net/";

    // As published, with the lines nothing here reads left out.
    private const string DebList = """
        Package: killermcp
        Version: 2.0.1
        Architecture: amd64
        Filename: pool/killermcp_2.0.1_amd64.deb
        Size: 38596048

        Package: killerpdf
        Version: 2.0.10
        Architecture: amd64
        Filename: pool/killerpdf_2.0.10_amd64.deb
        Size: 71303244
        Description: PDF editor
         Version: 9.9.9 is only a line of this text.

        Package: killerpdf
        Version: 2.0.9
        Architecture: amd64
        Filename: pool/killerpdf_2.0.9_amd64.deb
        Size: 69090760

        """;

    private const string RpmIndex = """
        <?xml version="1.0" encoding="UTF-8"?>
        <repomd xmlns="http://linux.duke.edu/metadata/repo" xmlns:rpm="http://linux.duke.edu/metadata/rpm">
          <revision>1798038074</revision>
          <data type="filelists"><location href="repodata/filelists.xml.gz"/></data>
          <data type="primary"><location href="repodata/0dbc-primary.xml.gz"/></data>
        </repomd>
        """;

    private const string RpmList = """
        <?xml version="1.0" encoding="UTF-8"?>
        <metadata xmlns="http://linux.duke.edu/metadata/common" xmlns:rpm="http://linux.duke.edu/metadata/rpm" packages="2">
        <package type="rpm">
          <name>killerpdf</name>
          <arch>x86_64</arch>
          <version epoch="0" ver="2.0.10" rel="1"/>
          <size package="80210284" installed="61248644" archive="0"/>
          <location href="pool/killerpdf-2.0.10-1.x86_64.rpm"/>
        </package>
        <package type="rpm">
          <name>killerpdf</name>
          <arch>x86_64</arch>
          <version epoch="0" ver="2.0.9" rel="1"/>
          <size package="78210284" installed="61248644" archive="0"/>
          <location href="pool/killerpdf-2.0.9-1.x86_64.rpm"/>
        </package>
        </metadata>
        """;

    private static HttpResponseMessage Ok(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text) };

    private static HttpResponseMessage Zipped(string text)
    {
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionMode.Compress)) gzip.Write(Encoding.UTF8.GetBytes(text));
        return new(HttpStatusCode.OK) { Content = new ByteArrayContent(packed.ToArray()) };
    }

    private static string GitHubHas(string version, PackageKind kind) =>
        $$"""{"tag_name":"v{{version}}","assets":[{"name":"{{App(kind).Installer}}","size":5}]}""";

    private static KillerApp App(PackageKind kind, string name = "KillerPDF") => LinuxApps.For(kind).Single(app => app.Name == name);

    private static FakeGitHub Network(PackageKind kind, string gitHub = "2.0.10") => new(request => request.RequestUri!.AbsoluteUri switch
    {
        Repo + "apt/dists/stable/main/binary-amd64/Packages" => Ok(DebList),
        Repo + "rpm/repodata/repomd.xml" => Ok(RpmIndex),
        Repo + "rpm/repodata/0dbc-primary.xml.gz" => Zipped(RpmList),
        "https://api.github.com/repos/SteveTheKiller/KillerPDF/releases/latest" => Ok(GitHubHas(gitHub, kind)),
        _ => new(HttpStatusCode.NotFound),
    });

    [Theory]
    [InlineData(PackageKind.Deb, 71303244)]
    [InlineData(PackageKind.Rpm, 80210284)]
    public async Task The_newest_version_in_the_repository_is_the_one_on_offer(PackageKind kind, long size)
    {
        var answer = await new PackageRepository(kind, Network(kind)).LatestAsync(App(kind));

        Assert.Equal(new Version(2, 0, 10), answer.Version);
        Assert.Equal(size, answer.Size);
        Assert.Null(answer.Failure);
        Assert.Null(answer.OnGitHub);
    }

    [Theory]
    [InlineData(PackageKind.Deb, null, "New", "NewInRepo")]
    [InlineData(PackageKind.Rpm, "2.0.9", "Update", "UpdateInRepo")]
    [InlineData(PackageKind.Deb, "2.0.10", "Current", "CurrentInRepo")]
    public async Task A_row_names_the_repository_only_when_github_has_another_version(PackageKind kind, string? installed, string same, string differs)
    {
        foreach (var (gitHub, words) in new[] { ("2.0.10", same), ("2.1.0", differs) })
        {
            var row = new AppChoice(App(kind));

            Assert.Null(await AppCheck.RunAsync([row], (_, everyone) => everyone ? installed : null, new PackageRepository(kind, Network(kind, gitHub))));

            Assert.Equal(words, row.StateWords);
            Assert.Equal("2.0.10", row.LatestText);
        }
    }

    /// <summary>Installed from GitHub, where a release is first.</summary>
    [Fact]
    public async Task A_newer_version_than_the_repositorys_is_not_called_its_newest()
    {
        var row = new AppChoice(App(PackageKind.Deb));

        await AppCheck.RunAsync([row], (_, everyone) => everyone ? "2.1.0" : null, new PackageRepository(PackageKind.Deb, Network(PackageKind.Deb, "2.1.0")));

        Assert.Equal("Current", row.StateWords);
    }

    [Fact]
    public async Task An_app_that_was_missing_is_found_once_it_is_published()
    {
        bool published = false;
        var network = new FakeGitHub(request => request.RequestUri!.Host != "packages.killertools.net" ? new(HttpStatusCode.NotFound) : Ok(published ? DebList : ""));
        var repository = new PackageRepository(PackageKind.Deb, network);
        Assert.Equal(CheckFailure.Unreadable, (await repository.LatestAsync(App(PackageKind.Deb))).Failure);

        published = true;

        Assert.Equal(new Version(2, 0, 10), (await repository.LatestAsync(App(PackageKind.Deb))).Version);
    }

    [Fact]
    public async Task Without_github_the_repository_answers_all_the_same()
    {
        var network = new FakeGitHub(request => request.RequestUri!.Host == "packages.killertools.net" ? Ok(DebList)
            : throw new HttpRequestException("no", new System.Net.Sockets.SocketException(11001)));

        var answer = await new PackageRepository(PackageKind.Deb, network).LatestAsync(App(PackageKind.Deb));

        Assert.Equal(new Version(2, 0, 10), answer.Version);
        Assert.Null(answer.Failure);
    }

    [Fact]
    public async Task One_list_answers_for_all_apps_and_a_second_try_reads_it_again()
    {
        bool offline = true;
        var working = Network(PackageKind.Deb);
        int lists = 0;
        var network = new FakeGitHub(request =>
        {
            if (request.RequestUri!.Host != "packages.killertools.net") return new(HttpStatusCode.NotFound);
            Interlocked.Increment(ref lists);
            return offline ? throw new HttpRequestException("no", new IOException("closed")) : Ok(DebList);
        });
        var rows = new[] { "KillerPDF", "KillerMCP" }.Select(name => new AppChoice(App(PackageKind.Deb, name))).ToList();
        var repository = new PackageRepository(PackageKind.Deb, network);

        Assert.Equal(CheckFailure.Offline, await AppCheck.RunAsync(rows, (_, _) => null, repository));
        (offline, lists) = (false, 0);
        Assert.Null(await AppCheck.RunAsync(rows, (_, _) => null, repository));

        Assert.Equal(1, lists);
        Assert.All(rows, row => Assert.True(row.CanChoose));
    }

    [Theory]
    [InlineData(PackageKind.Deb)]
    [InlineData(PackageKind.Rpm)]
    public async Task An_app_the_repository_does_not_have_says_that_there_is_no_linux_version(PackageKind kind)
    {
        var row = new AppChoice(App(kind, "KillerShell")) { IsWanted = true };

        Assert.Null(await AppCheck.RunAsync([row], (_, _) => null, new PackageRepository(kind, Network(kind))));

        Assert.Equal(AppState.NoVersion, row.State);
        Assert.False(row.CanChoose || row.IsChosen);
    }

    /// <summary>A release is on GitHub first. Until the repository has it too, that isn't "no Linux version".</summary>
    [Fact]
    public async Task An_app_that_only_github_has_so_far_can_be_asked_about_again()
    {
        var network = new FakeGitHub(request => Ok(request.RequestUri!.Host == "packages.killertools.net" ? DebList
            : """{"tag_name":"v2.0.0","assets":[{"name":"KillerBench-linux-amd64.deb","size":5}]}"""));
        var row = new AppChoice(App(PackageKind.Deb, "KillerBench"));

        Assert.Equal(CheckFailure.Unreadable, await AppCheck.RunAsync([row], (_, _) => null, new PackageRepository(PackageKind.Deb, network)));

        Assert.Equal(AppState.NewUnknown, row.State);
        Assert.False(row.IsAnswered);
    }

    [Fact]
    public async Task An_installed_app_the_repository_does_not_have_is_not_called_missing()
    {
        var row = new AppChoice(App(PackageKind.Deb, "KillerBench"));

        await AppCheck.RunAsync([row], (_, everyone) => everyone ? "2.0.0" : null, new PackageRepository(PackageKind.Deb, Network(PackageKind.Deb)));

        Assert.Equal(AppState.InstalledUnknown, row.State);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>Sign in to this network</html>")]
    public async Task A_list_without_any_package_says_nothing_about_an_app(string list)
    {
        var row = new AppChoice(App(PackageKind.Deb, "KillerShell"));

        Assert.Equal(CheckFailure.Unreadable, await AppCheck.RunAsync([row], (_, _) => null, new PackageRepository(PackageKind.Deb, new FakeGitHub(_ => Ok(list)))));

        Assert.Equal(AppState.NewUnknown, row.State);
    }

    // The answer begins, and then the connection is gone.
    private sealed class BreaksOff : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => throw new IOException("reset");
        protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(new Broken());
        protected override bool TryComputeLength(out long length) { length = 0; return false; }

        private sealed class Broken : MemoryStream
        {
            public override int Read(Span<byte> buffer) => throw new IOException("reset");
            public override int Read(byte[] buffer, int offset, int count) => throw new IOException("reset");
            public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancel = default) => throw new IOException("reset");
        }
    }

    [Fact]
    public async Task An_rpm_list_that_breaks_off_is_a_lost_connection()
    {
        var network = new FakeGitHub(request => request.RequestUri!.AbsolutePath.EndsWith("repomd.xml") ? Ok(RpmIndex) : new(HttpStatusCode.OK) { Content = new BreaksOff() });

        var answer = await new PackageRepository(PackageKind.Rpm, network).LatestAsync(App(PackageKind.Rpm));

        Assert.Equal(CheckFailure.Offline, answer.Failure);
    }

    [Fact]
    public async Task A_broken_rpm_list_is_unreadable_and_not_a_crash()
    {
        foreach (string index in new[] { "not xml", "<repomd/>", RpmIndex.Replace("repodata/0dbc-primary.xml.gz", "https://example.com/other.xml.gz") })
        {
            var answer = await new PackageRepository(PackageKind.Rpm, new FakeGitHub(_ => Ok(index))).LatestAsync(App(PackageKind.Rpm));
            Assert.Equal(CheckFailure.Unreadable, answer.Failure);
        }
    }
}
