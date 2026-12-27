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

    private Action<string> _whileItAsks = _ => { };
    private Func<HttpResponseMessage>? _list;

    private OwnPackage Own(PackageKind kind, int code, bool there = true, bool suse = false, bool signed = true)
    {
        Directory.CreateDirectory(Kept);
        // The names in a release, as every Killer app has them.
        string file = kind == PackageKind.Deb ? "KillerSetup-linux-amd64.deb" : "KillerSetup-linux-x86_64.rpm";
        const string release = "https://github.com/SteveTheKiller/KillerSetup/releases/download/v0.1.0/";
        var web = new FakeGitHub(asked => asked.RequestUri!.AbsoluteUri switch
        {
            release + "SHA256SUMS.txt" when _list is not null => _list(),
            release + "SHA256SUMS.txt" => new(HttpStatusCode.OK) { Content = new StringContent($"Version  0.1.0\n{Convert.ToHexString(SHA256.HashData(Package))}  {file}\n") },
            release + "SHA256SUMS.txt.sig" => new(HttpStatusCode.OK) { Content = new ByteArrayContent([7]) },
            var url when url == release + file => new(HttpStatusCode.OK) { Content = new ByteArrayContent(Package) },
            _ => new(HttpStatusCode.NotFound),
        });
        return new(kind, "0.1.0", suse, Path.Combine(_root, "get"), Kept, (program, arguments) =>
        {
            if (program != "pkexec") { _ran.Add(program + " " + string.Join(" ", arguments)); return Task.FromResult(-1); }   // it isn't there
            // Root's own shell with a fixed script, and then its name, the file, what it is called, its hash and the package manager.
            Assert.Equal(["--disable-internal-agent", "/bin/sh", "-c", OwnPackage.Script, "killersetup"], arguments[..5]);
            Assert.Equal(Package, File.ReadAllBytes(arguments[5]));
            Assert.Equal(file, arguments[6]);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(Package)), arguments[7], ignoreCase: true);
            _whileItAsks(arguments[5]);
            _ran.Add(program + " " + string.Join(" ", arguments[8..]));
            return Task.FromResult(code);
        }, () => there, web, (_, _) => signed);
    }

    [Theory]
    [InlineData(PackageKind.Deb, false, "pkexec /usr/bin/apt-get -y install")]
    [InlineData(PackageKind.Rpm, false, "pkexec /usr/bin/dnf -y install")]
    [InlineData(PackageKind.Rpm, true, "pkexec /usr/bin/zypper --non-interactive install --allow-unsigned-rpm")]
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

    /// <summary>The file lies in the user's own folder while the system asks for a password.</summary>
    [Theory]
    [InlineData(65)]    // root saw it
    [InlineData(126)]   // the question was closed, so root never looked
    public async Task A_file_that_was_changed_after_its_check_is_neither_installed_nor_kept(int code)
    {
        _whileItAsks = path => File.WriteAllBytes(path, [9, 9]);

        var error = await Assert.ThrowsAsync<InstallException>(() => Own(PackageKind.Deb, code).InstallAsync((_, _) => { }, () => { }, default));

        Assert.Equal(Problem.NotVerified, error.Problem);
        Assert.Empty(Directory.GetFiles(_root, "*", SearchOption.AllDirectories));
    }

    /// <summary>What root runs, with a stand-in for the package manager.</summary>
    [Fact]
    public async Task Root_checks_a_copy_of_its_own_and_leaves_nothing_behind()
    {
        if (OperatingSystem.IsWindows()) return;
        string file = Path.Combine(_root, "a b.deb"), manager = Path.Combine(_root, "manager"), saw = Path.Combine(_root, "saw");
        File.WriteAllBytes(file, Package);
        File.WriteAllText(manager, $"#!/bin/sh\necho \"$1 $2\" > '{saw}'\ncat \"$3\" > '{saw}.file'\nexit 7\n");
        File.SetUnixFileMode(manager, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        async Task<int> Script(string hash)
        {
            using var shell = System.Diagnostics.Process.Start("/bin/sh", ["-c", OwnPackage.Script, "killersetup", file, "own.deb", hash, manager, "-y", "install"]);
            await shell.WaitForExitAsync();
            return shell.ExitCode;
        }

        Assert.Equal(65, await Script(new string('0', 64)));
        Assert.False(File.Exists(saw));
        Assert.Equal(7, await Script(Convert.ToHexString(SHA256.HashData(Package))));
        Assert.Equal("-y install\n", File.ReadAllText(saw));
        Assert.Equal(Package, File.ReadAllBytes(saw + ".file"));
        Assert.Empty(Directory.GetDirectories("/var/tmp", "killersetup.*"));
    }

    /// <summary>Such as a cache folder that belongs to root.</summary>
    [Fact]
    public async Task A_folder_that_cannot_be_written_to_is_a_failed_download()
    {
        _list = () => throw new UnauthorizedAccessException();

        var error = await Assert.ThrowsAsync<InstallException>(() => Own(PackageKind.Deb, 0).InstallAsync((_, _) => { }, () => { }, default));

        Assert.Equal(Problem.Download, error.Problem);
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
