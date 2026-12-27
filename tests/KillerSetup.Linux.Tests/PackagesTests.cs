using System.Net;
using KillerSetup.Features.Catalog;
using KillerSetup.Features.Wizard;
using KillerSetup.Packages;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>What a Linux computer installs with, which apps it can have, and what is on it.</summary>
public class PackagesTests
{
    private static PackageKind On(params string[] files) => PackageSystem.Detect(path => files.Contains(path));

    [Fact]
    public void The_package_manager_decides_and_not_the_distros_name()
    {
        Assert.Equal(PackageKind.Deb, On("/usr/bin/apt-get", "/usr/bin/dpkg-query", OwnList));
        Assert.Equal(PackageKind.Rpm, On("/usr/bin/dnf", "/usr/bin/rpm"));
        Assert.Equal(PackageKind.Rpm, On("/usr/bin/zypper", "/usr/bin/rpm"));
        Assert.Equal(PackageKind.AppImage, On("/usr/bin/pacman"));
        // rpm alone, as a tool on another system, installs nothing from a repository.
        Assert.Equal(PackageKind.AppImage, On("/usr/bin/pacman", "/usr/bin/rpm"));
    }

    [Fact]
    public void A_debian_system_with_rpm_tools_on_it_stays_a_debian_system() =>
        Assert.Equal(PackageKind.Deb, On("/usr/bin/apt-get", "/usr/bin/dpkg-query", OwnList, "/usr/bin/rpm", "/usr/bin/dnf"));

    /// <summary>What dpkg writes about itself where it was installed as a Debian package.</summary>
    private const string OwnList = "/var/lib/dpkg/info/dpkg.list";

    [Fact]
    public void A_fedora_system_with_debian_tools_on_it_stays_a_fedora_system() =>
        Assert.Equal(PackageKind.Rpm, On("/usr/bin/apt-get", "/usr/bin/dpkg-query", "/usr/bin/rpm", "/usr/bin/dnf"));

    [Theory]
    [InlineData("/run/ostree-booted")]              // Fedora Silverblue and its relatives
    [InlineData("/usr/sbin/transactional-update")]  // openSUSE MicroOS and its relatives
    public void A_system_whose_base_is_read_only_takes_appimages(string sign) =>
        Assert.Equal(PackageKind.AppImage, On("/usr/bin/dnf", "/usr/bin/zypper", "/usr/bin/rpm", sign));

    [Theory]
    [InlineData(PackageKind.Deb, "KillerPDF-linux-amd64.deb")]
    [InlineData(PackageKind.Rpm, "KillerPDF-linux-x86_64.rpm")]
    [InlineData(PackageKind.AppImage, "KillerPDF-x86_64.AppImage")]
    public void Each_system_takes_its_own_file(PackageKind kind, string file)
    {
        var app = LinuxApps.For(kind).Single(app => app.Name == "KillerPDF");

        Assert.Equal(file, app.Installer);
        Assert.False(app.NeedsNet10);   // the Linux programs carry what they run on
    }

    [Theory]
    [InlineData(PackageKind.Deb, "KillerShell KillerBench", "")]
    [InlineData(PackageKind.AppImage, "KillerShell KillerBench", "KillerMCP")]
    public void The_list_is_the_same_everywhere_and_says_which_apps_cannot_be_had(PackageKind kind, string noVersion, string noAppImage)
    {
        var apps = LinuxApps.For(kind);

        Assert.Equal(KillerApps.All.Select(app => app.Name), apps.Select(app => app.Name));
        Assert.Equal(noVersion, string.Join(" ", apps.Where(app => app.Missing == MissingBuild.Version).Select(app => app.Name)));
        Assert.Equal(noAppImage, string.Join(" ", apps.Where(app => app.Missing == MissingBuild.AppImage).Select(app => app.Name)));
    }

    [Fact]
    public async Task An_app_without_a_linux_version_says_so_and_github_is_not_asked_about_it()
    {
        var rows = LinuxApps.For(PackageKind.AppImage).Where(app => app.Name is "KillerShell" or "KillerMCP").Select(app => new AppChoice(app) { IsWanted = true }).ToList();
        var gitHub = new FakeGitHub(_ => new(HttpStatusCode.InternalServerError));

        Assert.Null(await AppCheck.RunAsync(rows, (_, _) => null, new GitHubReleases(gitHub)));

        Assert.Equal(["NoVersion", "NoAppImage"], rows.Select(row => row.State.ToString()));
        Assert.All(rows, row => Assert.False(row.CanChoose || row.IsChosen));
        Assert.All(rows, row => Assert.True(row.IsAnswered));
        Assert.Empty(gitHub.Asked);
    }

    [Theory]
    [InlineData("installed 2.0.1", "2.0.1")]
    [InlineData("installed 2.0.1-1", "2.0.1")]
    [InlineData("config-files 2.0.1", null)]   // removed, with its settings left behind
    [InlineData("not-installed ", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void On_a_debian_system_dpkg_says_what_is_installed(string? answer, string? version)
    {
        var installed = new InstalledPackages(PackageKind.Deb, (program, arguments) =>
        {
            Assert.Equal("dpkg-query", program);
            Assert.Equal(["-W", "-f", "${db:Status-Status} ${Version}", "killerpdf"], arguments);
            return answer;
        });

        Assert.Equal(version, installed.Version("KillerPDF", everyone: true));
    }

    [Theory]
    [InlineData("2.0.1", "2.0.1")]
    [InlineData("package killernotes is not installed", null)]
    [InlineData(null, null)]
    public void On_an_rpm_system_rpm_says_it(string? answer, string? version)
    {
        var installed = new InstalledPackages(PackageKind.Rpm, (program, arguments) =>
        {
            Assert.Equal("rpm", program);
            Assert.Equal(["-q", "--qf", "%{VERSION}", "killernotes"], arguments);
            return answer;
        });

        Assert.Equal(version, installed.Version("KillerNotes", everyone: true));
    }

    [Fact]
    public void A_package_is_always_for_everyone_and_no_package_manager_knows_an_appimage()
    {
        Assert.Null(new InstalledPackages(PackageKind.Deb, (_, _) => "installed 2.0.1").Version("KillerPDF", everyone: false));
        Assert.Null(new InstalledPackages(PackageKind.AppImage, (_, _) => throw new InvalidOperationException()).Version("KillerPDF", everyone: true));
    }

    [Fact]
    public async Task Without_a_network_it_says_offline_on_this_net_too()
    {
        foreach (Exception cause in new Exception[] { new System.Net.Sockets.SocketException(11001), new IOException("closed") })
        {
            var gitHub = new FakeGitHub(_ => throw new HttpRequestException("no", cause));
            Assert.Equal(CheckFailure.Offline, (await new GitHubReleases(gitHub).LatestAsync(new("KillerPDF", "KillerPDF.exe", "text"))).Failure);
        }
    }
}
