using KillerSetup.Features.Catalog;
using KillerSetup.Features.CommandLine;
using KillerSetup.Features.Install;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>KillerSetup from a terminal, on a made-up computer: nothing is downloaded and nothing is started.</summary>
public class SetupCommandsTests
{
    private sealed class FakeComputer : IInstallWork, IReleases, IElevatedWork
    {
        public readonly Dictionary<(string App, bool Everyone), string> Versions = [];
        public readonly List<string> Did = [];
        public readonly HashSet<string> Open = [], Broken = [];
        public bool HasRights, IsPackages, IsOffline;
        public Action<string>? Meanwhile;

        public bool HasNet10 { get; set; } = true;
        public string? DisplayVersion(string app, bool everyone) => Versions.TryGetValue((app, everyone), out string? version) ? version : null;

        public Task<ReleaseAnswer> LatestAsync(KillerApp app, CancellationToken cancel = default) =>
            Task.FromResult(IsOffline ? new ReleaseAnswer(null, null, CheckFailure.Offline) : new ReleaseAnswer(new Version(2, 0, 1), "v2.0.1", null));

        public Task<ReadyFile> DownloadAsync(AppJob? job, Action<long, long?> progress, CancellationToken cancel)
        {
            Meanwhile?.Invoke("get");
            cancel.ThrowIfCancellationRequested();
            if (job is not null && Broken.Contains(job.App.Name)) throw new InstallException(Problem.NotVerified);
            return Task.FromResult(new ReadyFile("file", "hash", job?.Version ?? new Version(10, 0, 16)));
        }

        Task<int> IInstallWork.InstallAsync(AppJob job, ReadyFile file) => Installed(job.App.Name, everyone: false);
        Task<int> IElevatedWork.InstallAsync(AppJob? job, ReadyFile file) => Installed(job?.App.Name ?? "NET", everyone: true);

        private Task<int> Installed(string app, bool everyone)
        {
            Did.Add(app + (everyone ? " for everyone" : ""));
            if (app == "NET") HasNet10 = true; else Versions[(app, everyone)] = "2.0.1";
            return Task.FromResult(0);
        }

        public Task<bool> FinishAsync(AppJob job) => Task.FromResult(true);
        public Task<IElevatedWork> AskPermissionAsync() { Did.Add("ask"); return Task.FromResult<IElevatedWork>(this); }
        public ISavedSettings SaveSettings(AppJob job) => throw new NotSupportedException();
        public Task<int> RemoveAccountCopyAsync(AppJob job) => throw new NotSupportedException();
        public IReadOnlyCollection<int> OpenPrograms(AppJob job) => Open.Contains(job.App.Name) ? [1] : [];
        public bool AskToClose(AppJob job) { Did.Add("close " + job.App.Name); return true; }
        public Task PauseAsync(CancellationToken cancel) => throw new InvalidOperationException("A command never waits for an open app.");
        public void Dispose() { }
    }

    private static async Task<(int Code, string[] Lines, string Error)> Run(FakeComputer computer, string command, CancellationToken cancel = default)
    {
        IReadOnlyList<KillerApp> apps = computer.IsPackages ? [.. KillerApps.All.Select(app => app with { IsPackage = true, NeedsNet10 = false, OneAccountOnly = false, OldOneRunsOn = true })] : KillerApps.All;
        var here = new Computer(computer.HasNet10, CanElevate: true, IsElevated: computer.HasRights && !computer.IsPackages);
        StringWriter output = new(), error = new();
        int code = await SetupCommands.RunAsync(command.Split([' '], StringSplitOptions.RemoveEmptyEntries),
            new("KillerSetup.exe", "2.0.0", apps, computer.DisplayVersion, computer, here, computer.HasRights, () => computer), output, error, cancel);
        return (code, output.ToString().Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries), error.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(false, "--app", "KillerPDF")]
    [InlineData(false, "--lang-file", "de.xaml")]
    [InlineData(true, "install", "KillerPDF")]
    [InlineData(true, "LIST")]
    [InlineData(true, "/?")]
    [InlineData(true, "instal")]   // a wrong word gets an answer in the terminal, never a window
    public void Only_a_start_without_a_command_opens_the_window(bool command, params string[] arguments) =>
        Assert.Equal(command, SetupCommands.IsCommand(arguments, "--app", "--lang-file"));

    [Fact]
    public async Task Any_apps_are_installed_in_one_command_whatever_the_case_of_their_names()
    {
        var computer = new FakeComputer();

        var (code, lines, _) = await Run(computer, "install killerscan KILLERNOTES KillerScan");

        Assert.Equal(0, code);
        Assert.Equal(["KillerScan", "KillerNotes"], computer.Did);
        Assert.Equal(["KillerScan: installed 2.0.1", "KillerNotes: installed 2.0.1"], lines);
    }

    [Fact]
    public async Task All_means_every_app()
    {
        var computer = new FakeComputer();

        var (code, lines, _) = await Run(computer, "install all");

        Assert.Equal(0, code);
        Assert.Equal(KillerApps.All.Select(app => app.Name + ": installed 2.0.1"), lines);
        Assert.DoesNotContain("ask", computer.Did);
    }

    [Theory]
    [InlineData("install KillerScan Notepad", "Notepad")]
    [InlineData("update Notepad", "Notepad")]
    [InlineData("install KillerScan --evryone", "--evryone")]
    [InlineData("instal KillerScan", "instal")]
    [InlineData("list KillerScan", "KillerScan")]
    [InlineData("install", "all")]
    public async Task What_it_does_not_know_installs_nothing(string command, string named)
    {
        var computer = new FakeComputer();

        var (code, lines, error) = await Run(computer, command);

        Assert.Equal(2, code);
        Assert.Empty(computer.Did);
        Assert.Empty(lines);
        Assert.Contains(named, error);
    }

    [Fact]
    public async Task An_unknown_name_gets_the_list_of_names()
    {
        string error = (await Run(new(), "install Notepad")).Error;

        foreach (var app in KillerApps.All) Assert.Contains(app.Name, error);
    }

    [Fact]
    public async Task What_is_there_already_is_fine_and_what_is_older_is_updated()
    {
        var computer = new FakeComputer { Versions = { [("KillerScan", false)] = "2.0.1", [("KillerNotes", false)] = "1.9.0" } };

        var (code, lines, _) = await Run(computer, "install KillerScan KillerNotes");

        Assert.Equal(0, code);
        Assert.Equal(["KillerScan: up to date, 2.0.1", "KillerNotes: updated from 1.9.0 to 2.0.1"], lines);
        Assert.Equal(["KillerNotes"], computer.Did);
    }

    [Fact]
    public async Task Update_leaves_out_what_is_not_installed()
    {
        var computer = new FakeComputer { Versions = { [("KillerNotes", false)] = "1.9.0" } };

        Assert.Equal(["KillerNotes: updated from 1.9.0 to 2.0.1"], (await Run(computer, "update")).Lines);
        Assert.Equal(["KillerNotes"], computer.Did);

        var (code, lines, _) = await Run(computer, "update KillerScan");
        Assert.Equal(1, code);
        Assert.StartsWith("KillerScan: failed, it isn't installed", lines.Single());
        Assert.Equal(0, (await Run(new(), "update")).Code);
    }

    [Fact]
    public async Task One_that_fails_changes_the_exit_code_and_not_the_others()
    {
        var computer = new FakeComputer { Broken = { "KillerScan" } };

        var some = await Run(computer, "install KillerScan KillerNotes");
        Assert.Equal(3, some.Code);
        Assert.StartsWith("KillerScan: failed, ", some.Lines[0]);
        Assert.Equal("KillerNotes: installed 2.0.1", some.Lines[1]);

        Assert.Equal(1, (await Run(computer, "install KillerScan")).Code);
    }

    [Fact]
    public async Task For_everyone_takes_administrator_rights_and_never_asks_for_them()
    {
        var normal = new FakeComputer { Versions = { [("KillerNotes", true)] = "1.9.0" } };

        Assert.Equal(5, (await Run(normal, "install KillerScan --everyone")).Code);
        var update = await Run(normal, "update");
        Assert.Equal(5, update.Code);
        Assert.StartsWith("KillerNotes: failed, ", update.Lines.Single());
        Assert.Empty(normal.Did);

        var administrator = new FakeComputer { HasRights = true };
        Assert.Equal(0, (await Run(administrator, "install KillerScan --everyone")).Code);
        Assert.Contains("KillerScan for everyone", administrator.Did);
    }

    /// <summary>As administrator an installer would put the app there for everyone, and nobody asked for that.</summary>
    [Fact]
    public async Task As_administrator_an_app_for_one_account_is_left_alone()
    {
        var computer = new FakeComputer { HasRights = true };

        var mine = await Run(computer, "install KillerScan");
        Assert.Equal(1, mine.Code);
        Assert.Contains("--everyone", mine.Lines.Single());

        // KillerMCP never goes in for everyone. The other one does all the same.
        var both = await Run(computer, "install KillerScan KillerMCP --everyone");
        Assert.Equal(3, both.Code);
        Assert.StartsWith("KillerMCP: failed, ", both.Lines[0]);
        Assert.DoesNotContain("--everyone", both.Lines[0]);
        Assert.Contains("KillerScan: installed 2.0.1", both.Lines);
    }

    [Fact]
    public async Task Windows_asks_only_for_a_missing_NET_10_and_never_when_it_is_quiet()
    {
        var computer = new FakeComputer { HasNet10 = false };

        var quiet = await Run(computer, "install KillerPDF KillerScan --quiet");
        Assert.Equal(3, quiet.Code);
        Assert.Contains(".NET 10", quiet.Lines[0]);
        Assert.Equal(["KillerScan"], computer.Did);
        Assert.Equal("", quiet.Error);

        var asks = await Run(computer, "install KillerPDF");
        Assert.Equal(0, asks.Code);
        Assert.Equal([".NET 10: installed", "KillerPDF: installed 2.0.1"], asks.Lines);
        Assert.Contains("ask", computer.Did);
    }

    [Fact]
    public async Task Packages_ask_the_way_the_window_does_and_quiet_needs_root()
    {
        var computer = new FakeComputer { IsPackages = true };
        Assert.Equal(5, (await Run(computer, "install KillerScan --quiet")).Code);
        Assert.Empty(computer.Did);

        Assert.Equal(0, (await Run(computer, "install KillerScan")).Code);
        Assert.Equal(["ask", "KillerScan for everyone"], computer.Did);

        Assert.Equal(0, (await Run(new() { IsPackages = true, HasRights = true }, "install KillerScan --quiet")).Code);
    }

    [Fact]
    public async Task An_open_app_is_skipped_or_updated_beside_and_never_closed()
    {
        var computer = new FakeComputer { Open = { "KillerNotes", "KillerScan" }, Versions = { [("KillerNotes", false)] = "1.9.0", [("KillerScan", false)] = "1.9.0" } };

        var (code, lines, _) = await Run(computer, "update");

        Assert.Equal(3, code);
        Assert.StartsWith("KillerNotes: failed, the app is open", lines[0]);
        Assert.StartsWith("KillerScan: updated from 1.9.0 to 2.0.1", lines[1]);
        Assert.Equal(["KillerScan"], computer.Did);
    }

    [Fact]
    public async Task An_app_that_is_there_twice_is_the_windows_to_sort_out()
    {
        var computer = new FakeComputer { Versions = { [("KillerScan", true)] = "2.0.1", [("KillerScan", false)] = "1.9.0" } };

        var (code, lines, _) = await Run(computer, "update");

        Assert.Equal(1, code);
        Assert.Contains("twice", lines.Single());
        Assert.Empty(computer.Did);
    }

    [Fact]
    public async Task Without_a_network_it_says_so()
    {
        var (code, lines, _) = await Run(new() { IsOffline = true }, "install KillerScan");

        Assert.Equal(1, code);
        Assert.Contains("internet", lines.Single());
    }

    [Fact]
    public async Task The_list_has_a_line_for_each_app()
    {
        var computer = new FakeComputer { Versions = { [("KillerScan", false)] = "1.9.0", [("KillerNotes", true)] = "2.0.0", [("KillerNotes", false)] = "1.8.0" } };

        var (code, lines, error) = await Run(computer, "list");

        Assert.Equal(0, code);
        Assert.Equal("", error);
        Assert.Equal(1 + KillerApps.All.Count, lines.Length);
        Assert.Matches(@"^KillerPDF +- +2\.0\.1$", lines[1]);
        Assert.Matches(@"^KillerNotes +2\.0\.0, 1\.8\.0 +2\.0\.1$", lines[2]);
        Assert.Matches(@"^KillerScan +1\.9\.0 +2\.0\.1$", lines[3]);

        computer.IsOffline = true;
        Assert.Equal(1, (await Run(computer, "list")).Code);
    }

    [Fact]
    public async Task Stopping_it_has_its_own_exit_code()
    {
        using var stop = new CancellationTokenSource();
        var computer = new FakeComputer { Meanwhile = _ => stop.Cancel() };

        Assert.Equal(130, (await Run(computer, "install KillerScan KillerNotes", stop.Token)).Code);
        Assert.Empty(computer.Did);
    }

    [Theory]
    [InlineData("help")]
    [InlineData("--help")]
    [InlineData("install --help")]
    public async Task The_help_fits_a_terminal(string command)
    {
        var (code, lines, _) = await Run(new(), command);

        Assert.Equal(0, code);
        Assert.All(lines, line => Assert.InRange(line.Length, 0, 80));
        Assert.Equal(["KillerSetup 2.0.0"], (await Run(new(), "--version")).Lines);
    }
}
