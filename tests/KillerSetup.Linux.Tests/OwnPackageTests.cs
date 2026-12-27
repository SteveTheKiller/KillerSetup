using System.Net;
using System.Security.Cryptography;
using KillerSetup.Features.Install;
using KillerSetup.Packages;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>The AppImage on a system with a package manager: it fetches KillerSetup's package and has the system install it.</summary>
public sealed class OwnPackageTests : IDisposable
{
    private static readonly byte[] Package = [1, 2, 3, 4];
    private readonly string _root = Directory.CreateTempSubdirectory("ks-own-").FullName;
    private readonly List<string> _ran = [];

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Kept => Path.Combine(_root, "Downloads");

    private OwnPackage Own(PackageKind kind, int code, bool there = true, bool suse = false, bool signed = true)
    {
        Directory.CreateDirectory(Kept);
        // The names in a release, as every Killer app has them.
        string file = kind == PackageKind.Deb ? "KillerSetup-linux-amd64.deb" : "KillerSetup-linux-x86_64.rpm";
        const string release = "https://github.com/SteveTheKiller/KillerSetup/releases/download/v0.1.0/";
        var web = new FakeGitHub(asked => asked.RequestUri!.AbsoluteUri switch
        {
            release + "SHA256SUMS.txt" => new(HttpStatusCode.OK) { Content = new StringContent($"Version  0.1.0\n{Convert.ToHexString(SHA256.HashData(Package))}  {file}\n") },
            release + "SHA256SUMS.txt.sig" => new(HttpStatusCode.OK) { Content = new ByteArrayContent([7]) },
            var url when url == release + file => new(HttpStatusCode.OK) { Content = new ByteArrayContent(Package) },
            _ => new(HttpStatusCode.NotFound),
        });
        return new(kind, "0.1.0", suse, Path.Combine(_root, "get"), Kept, (program, arguments) =>
        {
            if (program != "pkexec") { _ran.Add(program + " " + string.Join(" ", arguments)); return Task.FromResult(-1); }   // it isn't there
            Assert.Equal(Package, File.ReadAllBytes(arguments[^1]));
            Assert.Equal("--disable-internal-agent", arguments[0]);
            _ran.Add(program + " " + string.Join(" ", arguments[1..^1]) + " " + Path.GetFileName(arguments[^1]));
            return Task.FromResult(code);
        }, () => there, web, (_, _) => signed);
    }

    [Theory]
    [InlineData(PackageKind.Deb, false, "pkexec /usr/bin/apt-get -y install KillerSetup-linux-amd64.deb")]
    [InlineData(PackageKind.Rpm, false, "pkexec /usr/bin/dnf -y install KillerSetup-linux-x86_64.rpm")]
    [InlineData(PackageKind.Rpm, true, "pkexec /usr/bin/zypper --non-interactive install --allow-unsigned-rpm KillerSetup-linux-x86_64.rpm")]
    public async Task The_package_of_this_very_release_goes_to_the_systems_installer(PackageKind kind, bool suse, string ran)
    {
        bool asked = false;

        Assert.Null(await Own(kind, 0, suse: suse).InstallAsync((_, _) => Assert.False(asked), () => asked = true, default));

        Assert.True(asked);
        // Then Plasma is told to look for the icon again. A system without D-Bus's tool has the package all the same.
        Assert.Equal([ran, "dbus-send --session --type=signal /KIconLoader org.kde.KIconLoader.iconChanged int32:0"], _ran);
        // Nothing of it is left behind.
        Assert.Empty(Directory.GetFiles(_root, "*", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData(126, true)]   // the question was closed
    [InlineData(100, true)]   // the package manager failed
    [InlineData(0, false)]    // it said it was done and wasn't
    public async Task When_that_fails_the_checked_file_is_kept_where_the_user_finds_it(int code, bool there)
    {
        File.WriteAllText(Path.Combine(_root, "older"), "");

        string? kept = await Own(PackageKind.Deb, code, there).InstallAsync((_, _) => { }, () => { }, default);

        Assert.Equal(Path.Combine(Kept, "KillerSetup-linux-amd64.deb"), kept);
        Assert.Equal(Package, File.ReadAllBytes(kept!));
        // Trying again writes over it.
        Assert.Equal(kept, await Own(PackageKind.Deb, code, there).InstallAsync((_, _) => { }, () => { }, default));
    }

    [Fact]
    public async Task A_file_the_signed_list_does_not_vouch_for_never_reaches_the_installer()
    {
        var error = await Assert.ThrowsAsync<InstallException>(() => Own(PackageKind.Deb, 0, signed: false).InstallAsync((_, _) => { }, () => { }, default));

        Assert.Equal(Problem.NotVerified, error.Problem);
        Assert.Empty(_ran);
        Assert.Empty(Directory.GetFiles(_root, "*", SearchOption.AllDirectories));
    }
}
