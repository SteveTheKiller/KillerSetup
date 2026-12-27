using System.Net;
using System.Security.Cryptography;
using System.Text;
using KillerSetup.Features.Catalog;
using KillerSetup.Features.Install;
using KillerSetup.Packages;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>The apps as AppImages in the user's own Applications folder, for a system without a package manager we know.</summary>
public sealed class AppImagesTests : IDisposable
{
    private static readonly byte[] Program = Encoding.ASCII.GetBytes(new string('k', 5000)), Picture = [1, 2, 3];
    private static readonly AppJob Scan = new(LinuxApps.For(PackageKind.AppImage).Single(app => app.Name == "KillerScan"), new Version(2, 0, 1), "v2.0.1", Everyone: false);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "KillerSetup.Tests-" + Guid.NewGuid().ToString("N"));
    private string Home => Path.Combine(_root, "steve's $home");
    private string Data => Path.Combine(_root, "data");
    private string Image => Path.Combine(Home, "Applications", "KillerScan.AppImage");
    private string Entry => Path.Combine(Data, "applications", "KillerScan.desktop");

    // What an AppImage carries: its menu entry, under the name its windows go by, and its picture.
    private string _entry = "[Desktop Entry]\nX-AppImage-Version=2.0.1\nType=Application\nName=KillerScan\nExec=KillerScan %U\nIcon=killerscan\nActions=scan;\n\n"
        + "[Desktop Action scan]\nName=Scan\nIcon=system-search\nExec=KillerScan --uiscan\n";

    private AppImages Images() => new(Home, Data, (_, pattern) => pattern == "*.desktop"
        ? new Dictionary<string, byte[]> { ["KillerScan.desktop"] = Encoding.UTF8.GetBytes(_entry) } : new Dictionary<string, byte[]> { ["killerscan.png"] = Picture });

    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); }

    private string Downloaded()
    {
        string path = Path.Combine(_root, "download", "KillerScan-x86_64.AppImage");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, Program);
        return path;
    }

    [Fact]
    public void An_app_goes_into_the_Applications_folder_and_the_menu()
    {
        Assert.Null(Images().Version("KillerScan"));

        Images().Install("KillerScan", Downloaded());

        Assert.Equal("2.0.1", Images().Version("KillerScan"));
        Assert.Equal(Program, File.ReadAllBytes(Image));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(Image)!));
        string[] entry = File.ReadAllLines(Entry);
        // As the desktop reads it: quoted, a dollar sign escaped, and each backslash twice.
        string quoted = "\"" + Image.Replace("\\", "\\\\\\\\").Replace("$", "\\\\$") + "\"";
        Assert.Contains($"Exec={quoted} %U", entry);
        Assert.Contains($"Exec={quoted} --uiscan", entry);
        Assert.Contains("Icon=system-search", entry);
        Assert.DoesNotContain("NoDisplay=true", entry);
        string icon = Path.Combine(Data, "icons", "hicolor", "256x256", "apps", "killersetup-killerscan.png");
        Assert.Contains("Icon=killersetup-killerscan", entry);
        Assert.Equal(Picture, File.ReadAllBytes(icon));
    }

    [Fact]
    public void An_update_brings_the_file_and_the_entry_up_to_date()
    {
        Images().Install("KillerScan", Downloaded());
        _entry = _entry.Replace("2.0.1", "2.0.2").Replace("Name=Scan\n", "Name=Scan now\n");

        Images().Install("KillerScan", Downloaded());

        Assert.Equal("2.0.2", Images().Version("KillerScan"));
        Assert.Contains("Name=Scan now", File.ReadAllLines(Entry));
    }

    [Fact]
    public void A_menu_entry_the_user_made_or_changed_stays()
    {
        Images().Install("KillerScan", Downloaded());
        string changed = File.ReadAllText(Entry).Replace("Name=KillerScan", "Name=My scanner");
        File.WriteAllText(Entry, changed);

        Images().Install("KillerScan", Downloaded());

        Assert.Equal(changed, File.ReadAllText(Entry));
    }

    /// <summary>An app that ran from a folder keeps a hidden entry of its own. The one for the menu takes its place.</summary>
    [Fact]
    public void The_hidden_entry_an_app_wrote_itself_is_replaced()
    {
        const string hidden = "[Desktop Entry]\nNoDisplay=true\nExec=/old/KillerScan\n";
        string sum = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(hidden)))[..16];
        Directory.CreateDirectory(Path.GetDirectoryName(Entry)!);
        File.WriteAllText(Entry, hidden.Replace("[Desktop Entry]\n", $"[Desktop Entry]\nX-KillerScan-Check={sum}\n"));

        Images().Install("KillerScan", Downloaded());

        Assert.DoesNotContain("NoDisplay", File.ReadAllText(Entry));
    }

    [Fact]
    public void Without_a_menu_the_app_is_installed_all_the_same()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Data, "a file where the folder should be");

        Images().Install("KillerScan", Downloaded());

        Assert.Equal(Program, File.ReadAllBytes(Image));
    }

    // The release's list, its signature and the file.
    private FakeGitHub Web(string version = "2.0.1", string? hash = null) => new(asked =>
    {
        const string release = "https://github.com/SteveTheKiller/KillerScan/releases/download/v2.0.1/";
        return asked.RequestUri!.AbsoluteUri switch
        {
            release + "SHA256SUMS.txt" => new(HttpStatusCode.OK)
            { Content = new StringContent($"Version  {version}\n{hash ?? Convert.ToHexString(SHA256.HashData(Program))}  KillerScan-x86_64.AppImage\n") },
            release + "SHA256SUMS.txt.sig" => new(HttpStatusCode.OK) { Content = new ByteArrayContent([7]) },
            release + "KillerScan-x86_64.AppImage" => new(HttpStatusCode.OK) { Content = new ByteArrayContent(Program) },
            _ => new(HttpStatusCode.NotFound),
        };
    });

    private Task<ReadyFile> Get(FakeGitHub web, bool signed = true) =>
        new AppImageDownloads(Path.Combine(_root, "get"), web, (_, signature) => signed && signature is [7]).AppAsync(Scan, null, default);

    [Fact]
    public async Task An_AppImage_the_signed_list_names_is_given_out()
    {
        var file = await Get(Web());

        Assert.Equal(Program, File.ReadAllBytes(file.Path));
        Assert.Equal(new Version(2, 0, 1), file.Version);
    }

    [Theory]
    [InlineData("2.0.1", null, false)]     // not signed by us
    [InlineData("2.0.0", null, true)]      // an older release's list under a newer tag
    [InlineData("2.0.1", "00", true)]      // another file
    public async Task Any_other_is_refused_and_thrown_away(string version, string? hash, bool signed)
    {
        var error = await Assert.ThrowsAsync<InstallException>(() => Get(Web(version, hash is null ? null : new string('0', 64)), signed));

        Assert.Equal(Problem.NotVerified, error.Problem);
        Assert.Empty(Directory.Exists(Path.Combine(_root, "get")) ? Directory.GetFiles(Path.Combine(_root, "get"), "*", SearchOption.AllDirectories) : []);
    }

    [Theory]
    [InlineData("/opt/KillerScan/KillerScan", null, null, true)]
    [InlineData("/opt/KillerScan/KillerScan (deleted)", null, null, true)]
    [InlineData("/usr/lib/killerscan/KillerScan", null, null, true)]   // where KillerPDF's package puts itself
    [InlineData("/opt/KillerScanner/KillerScanner", null, null, false)]
    [InlineData("/tmp/.mount_abc/usr/lib/killerscan/KillerScan", "/home/me/Applications/KillerScan.AppImage", "/tmp/.mount_abc", true)]
    [InlineData("/usr/bin/firefox", "/home/me/Applications/KillerScan.AppImage", "/tmp/.mount_abc", false)]   // started from the app
    [InlineData("/tmp/.mount_abc/usr/lib/killerscan/KillerScan", "/home/me/Downloads/KillerScan.AppImage", "/tmp/.mount_abc", false)]
    [InlineData(null, null, null, false)]
    public void A_running_program_is_told_from_its_neighbors(string? program, string? image, string? mount, bool ours) =>
        Assert.Equal(ours, RunningPrograms.IsOf("KillerScan", "/home/me/Applications/KillerScan.AppImage", program, image, mount));
}
