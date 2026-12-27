using KillerSetup.Features.Catalog;
using KillerSetup.Features.Install;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>A whole run on a made-up computer: nothing is downloaded and nothing is started.</summary>
public class InstallRunTests
{
    private static readonly Version Newest = new(2, 0, 1);

    /// <summary>Remembers what was done, in order, and changes its list of installed apps the way an installer does.</summary>
    private sealed class FakeComputer : IInstallWork
    {
        public readonly List<string> Did = [];
        public readonly Dictionary<string, Problem> NoDownload = [];
        public readonly Dictionary<string, int> ExitCodes = [];
        public readonly Dictionary<(string App, bool Everyone), string> Versions = [];
        public readonly HashSet<string> Open = [], ClosesWhenAsked = [];
        public string? SaysDoneButIsNot;
        public bool SaysNo;
        public Action<string>? Meanwhile;

        public bool HasNet10 { get; set; } = true;
        public string? DisplayVersion(string app, bool everyone) => Versions.TryGetValue((app, everyone), out string version) ? version : null;

        public Task<ReadyFile> DownloadAsync(AppJob? job, Action<long, long?> progress, CancellationToken cancel)
        {
            string name = job?.App.Name ?? "NET";
            Did.Add("get " + name);
            Meanwhile?.Invoke("get " + name);
            cancel.ThrowIfCancellationRequested();
            if (NoDownload.TryGetValue(name, out var problem)) throw new InstallException(problem);
            progress(7, 7);
            return Task.FromResult(new ReadyFile(name + ".exe", "hash", job?.Version ?? new Version(10, 0, 16)));
        }

        public Task<int> InstallAsync(AppJob job, ReadyFile file) => Task.FromResult(Installed(job.App.Name, "install ", job.Version, everyone: false));

        public Task<IElevatedWork> AskPermissionAsync()
        {
            Did.Add("ask");
            Meanwhile?.Invoke("ask");
            return SaysNo ? throw new InstallException(Problem.NoPermission) : Task.FromResult<IElevatedWork>(new Elevated(this));
        }

        /// <summary>The number of the app's running program. An app that is started again gets another one.</summary>
        public int Program = 1;
        public bool CanBeAsked = true;

        public IReadOnlyCollection<int> OpenPrograms(AppJob job) => Open.Contains(job.App.Name) ? [Program] : [];

        public bool AskToClose(AppJob job)
        {
            Did.Add("close " + job.App.Name);
            if (ClosesWhenAsked.Contains(job.App.Name)) Open.Remove(job.App.Name);
            return CanBeAsked;
        }

        public Task PauseAsync(CancellationToken cancel) { Meanwhile?.Invoke("pause"); cancel.ThrowIfCancellationRequested(); return Task.CompletedTask; }

        public readonly HashSet<string> NotFinished = [];

        public Task<bool> FinishAsync(AppJob job)
        {
            if (job.App.IsPackage) Did.Add("finish " + job.App.Name);
            return Task.FromResult(!NotFinished.Contains(job.App.Name));
        }

        public string? KeptAt;
        public bool Stays, RemovesTheOther;

        public ISavedSettings SaveSettings(AppJob job)
        {
            Did.Add("save " + job.App.Name);
            Meanwhile?.Invoke("save " + job.App.Name);
            return new Saved(this);
        }

        public Task<int> RemoveAccountCopyAsync(AppJob job)
        {
            Did.Add("remove " + job.App.Name);
            if (!Stays) Versions.Remove((job.App.Name, false));
            return Task.FromResult(ExitCodes.TryGetValue("remove", out int code) ? code : 0);
        }

        private sealed class Saved(FakeComputer computer) : ISavedSettings
        {
            public string? PutBack(bool keepFile) { computer.Did.Add(keepFile ? "put back and keep" : "put back"); return computer.KeptAt; }
        }

        private int Installed(string app, string how, Version version, bool everyone)
        {
            Did.Add(how + app);
            Meanwhile?.Invoke(how + app);
            int code = ExitCodes.TryGetValue(app, out int own) ? own : 0;
            if (code is 0 or 3010 && app != SaysDoneButIsNot)
                if (app == "NET") HasNet10 = true; else Versions[(app, everyone)] = version.ToString();
            if (RemovesTheOther && everyone) Versions.Remove((app, false));
            return code;
        }

        private sealed class Elevated(FakeComputer computer) : IElevatedWork
        {
            public Task<int> InstallAsync(AppJob? job, ReadyFile file) =>
                Task.FromResult(computer.Installed(job?.App.Name ?? "NET", "elevated ", job?.Version ?? file.Version, everyone: true));
            public void Dispose() => computer.Did.Add("permission over");
        }
    }

    private static AppJob Job(string name, bool everyone = false, bool net10 = false) => new(new KillerApp(name, name + ".exe", "text", net10), Newest, "v2.0.1", everyone);

    private static async Task<InstallRun> Run(FakeComputer computer, bool net10, params AppJob[] jobs)
    {
        foreach (var job in jobs.Where(job => job.Everyone)) computer.Versions[(job.App.Name, true)] = "2.0.0";
        var run = new InstallRun(new InstallPlan(net10, jobs), computer);
        await run.RunAsync();
        return run;
    }

    private static string[] Ends(InstallRun run) => [.. run.Steps.Select(step => $"{step.Name} {step.State}{(step.Problem is { } why ? " " + why : "")}")];

    [Fact]
    public async Task Everything_is_fetched_before_the_one_question_and_NET_10_goes_first()
    {
        var computer = new FakeComputer { HasNet10 = false };

        var run = await Run(computer, net10: true, Job("Ours", everyone: true), Job("Mine", net10: true));

        Assert.Equal(["get NET", "get Ours", "get Mine", "ask", "elevated NET", "elevated Ours", "permission over", "install Mine"], computer.Did);
        Assert.Equal([".NET 10 Done", "Ours Done", "Mine Done"], Ends(run));
    }

    [Fact]
    public async Task Work_for_this_account_alone_asks_nothing()
    {
        var computer = new FakeComputer();

        await Run(computer, net10: false, Job("Mine"));

        Assert.Equal(["get Mine", "install Mine"], computer.Did);
    }

    [Fact]
    public async Task No_to_the_question_still_installs_what_needs_no_permission()
    {
        var computer = new FakeComputer { HasNet10 = false, SaysNo = true };

        var run = await Run(computer, net10: true, Job("Ours", everyone: true), Job("Needs", net10: true), Job("Plain"));

        Assert.Equal([".NET 10 Failed NoPermission", "Ours Failed NoPermission", "Needs Failed NoNet10", "Plain Done"], Ends(run));
        Assert.DoesNotContain(computer.Did, did => did.StartsWith("elevated"));
    }

    [Fact]
    public async Task One_bad_download_drops_only_that_app()
    {
        var computer = new FakeComputer { NoDownload = { ["Bad"] = Problem.NotVerified } };

        var run = await Run(computer, net10: false, Job("Bad"), Job("Good"));

        Assert.Equal(["Bad Failed NotVerified", "Good Done"], Ends(run));
        Assert.DoesNotContain("install Bad", computer.Did);
    }

    /// <summary>Such as a virus scanner that locks a file. It ends that app, never the run.</summary>
    [Theory]
    [InlineData("get Ours", "Ours Failed Failed", "Mine Done")]
    [InlineData("ask", "Ours Failed Failed", "Mine Done")]
    [InlineData("elevated Ours", "Ours Failed Failed", "Mine Done")]
    [InlineData("install Mine", "Ours Done", "Mine Failed Failed")]
    public async Task An_error_nobody_expected_ends_only_what_it_happened_to(string where, params string[] ends)
    {
        var computer = new FakeComputer();
        computer.Meanwhile = what => { if (what == where) throw new UnauthorizedAccessException(); };

        Assert.Equal(ends, Ends(await Run(computer, net10: false, Job("Ours", everyone: true), Job("Mine"))));
    }

    [Fact]
    public async Task Without_NET_10_the_apps_that_need_it_are_never_started()
    {
        var download = new FakeComputer { HasNet10 = false, NoDownload = { ["NET"] = Problem.Offline } };
        var install = new FakeComputer { HasNet10 = false, ExitCodes = { ["NET"] = 1603 } };

        Assert.Equal([".NET 10 Failed Offline", "Needs Failed NoNet10", "Plain Done"], Ends(await Run(download, net10: true, Job("Needs", net10: true), Job("Plain"))));
        Assert.DoesNotContain("get Needs", download.Did);
        Assert.DoesNotContain("ask", download.Did);
        Assert.Equal([".NET 10 Failed Failed", "Needs Failed NoNet10", "Plain Done"], Ends(await Run(install, net10: true, Job("Needs", net10: true), Job("Plain"))));
        Assert.DoesNotContain("install Needs", install.Did);
    }

    [Fact]
    public async Task NET_10_is_left_out_when_no_app_needs_it_any_more()
    {
        var none = new FakeComputer { HasNet10 = false, NoDownload = { ["Needs"] = Problem.Download } };
        var one = new FakeComputer { HasNet10 = false, NoDownload = { ["Needs"] = Problem.Download } };

        Assert.Equal([".NET 10 Failed NotNeeded", "Needs Failed Download", "Plain Done"], Ends(await Run(none, net10: true, Job("Needs", net10: true), Job("Plain"))));
        Assert.DoesNotContain("ask", none.Did);
        // That is no fault, so its bar is empty and not red.
        var left = new InstallRun(new InstallPlan(true, [Job("Needs", net10: true)]), new FakeComputer { HasNet10 = false, NoDownload = { ["Needs"] = Problem.Download } });
        await left.RunAsync();
        Assert.Equal(new RunBar(0, false, false), RunProgress.Of(left.Steps[0], 1));
        Assert.True(RunProgress.Of(left.Steps[1], 1).HasStopped);
        Assert.Equal([".NET 10 Done", "Needs Failed Download", "Other Done"], Ends(await Run(one, net10: true, Job("Needs", net10: true), Job("Other", net10: true))));
    }

    /// <summary>A newer release can come out, or the app can update itself, between the check and the run.</summary>
    [Fact]
    public async Task The_version_that_is_there_is_the_one_that_is_said()
    {
        var newer = new FakeComputer();
        newer.Meanwhile = what => { if (what == "install Mine") newer.SaysDoneButIsNot = "Mine"; newer.Versions[("Mine", false)] = what == "install Mine" ? "2.0.2" : "2.0.0"; };
        var already = new FakeComputer { Versions = { [("Mine", false)] = "2.0.2" } };

        Assert.Equal(new Version(2, 0, 2), (await Run(newer, net10: false, Job("Mine"))).Steps[0].Found);
        Assert.Equal(new Version(2, 0, 2), (await Run(already, net10: false, Job("Mine"))).Steps[0].Found);
        Assert.Equal(Newest, (await Run(new FakeComputer(), net10: false, Job("Mine"))).Steps[0].Found);
    }

    [Fact]
    public async Task An_installer_that_says_done_and_changed_nothing_has_failed()
    {
        var computer = new FakeComputer { SaysDoneButIsNot = "Mine" };

        Assert.Equal(["Mine Failed Failed"], Ends(await Run(computer, net10: false, Job("Mine"))));
    }

    [Theory]
    [InlineData(1, Problem.Failed)]
    [InlineData(10, Problem.NoNet10)]
    [InlineData(112, Problem.DiskFull)]
    [InlineData(1618, Problem.Busy)]
    [InlineData(1625, Problem.NotVerified)]
    public async Task An_installers_exit_code_becomes_a_reason(int code, Problem problem)
    {
        var computer = new FakeComputer { ExitCodes = { ["Mine"] = code } };

        Assert.Equal([$"Mine Failed {problem}"], Ends(await Run(computer, net10: false, Job("Mine"))));
    }

    [Fact]
    public async Task NET_10_that_wants_a_restart_is_installed()
    {
        var computer = new FakeComputer { HasNet10 = false, ExitCodes = { ["NET"] = 3010 } };

        var run = await Run(computer, net10: true, Job("Needs", net10: true));

        Assert.Equal([".NET 10 Done", "Needs Done"], Ends(run));
        Assert.True(run.NeedsRestart);
    }

    [Fact]
    public async Task An_open_app_is_waited_for_and_never_closed_unasked()
    {
        var computer = new FakeComputer { Open = { "Mine" } };
        int pauses = 0;
        computer.Meanwhile = what => { if (what == "pause" && ++pauses == 3) computer.Open.Clear(); };

        var run = await Run(computer, net10: false, Job("Mine"));

        Assert.Equal(["Mine Done"], Ends(run));
        Assert.DoesNotContain("close Mine", computer.Did);
        Assert.Equal(3, pauses);
    }

    [Fact]
    public async Task An_open_app_can_be_asked_to_close_or_left_out()
    {
        var asked = new FakeComputer { Open = { "Mine" }, ClosesWhenAsked = { "Mine" } };
        var run = new InstallRun(new InstallPlan(false, [Job("Mine")]), asked);
        asked.Meanwhile = what => { if (what != "pause") return; Assert.Equal(StepState.AppOpen, run.Steps[0].State); run.AskToClose(); };
        await run.RunAsync();
        Assert.Equal(["Mine Done"], Ends(run));

        var skipped = new FakeComputer { Open = { "Mine" } };
        var other = new InstallRun(new InstallPlan(false, [Job("Mine"), Job("Next")]), skipped);
        skipped.Meanwhile = what => { if (what == "pause") other.Skip(); };
        await other.RunAsync();
        Assert.Equal(["Mine Failed AppOpen", "Next Done"], Ends(other));
    }

    /// <summary>KillerShell's desktop bar and KillerShot's tray icon have no window to close. Their installers put the new
    /// version beside the running one.</summary>
    [Theory]
    [InlineData("KillerShell", true)]
    [InlineData("KillerNotes", false)]
    public async Task An_app_that_stays_open_after_the_question_is_updated_only_when_its_installer_can(string name, bool can)
    {
        var app = KillerApps.All.Single(app => app.Name == name);
        var computer = new FakeComputer { Open = { name } };
        var run = new InstallRun(new InstallPlan(false, [new AppJob(app, Newest, "v2.0.1", false)]), computer);
        int pauses = 0;
        computer.Meanwhile = what =>
        {
            if (what != "pause") return;
            if (++pauses == 5) run.AskToClose();
            if (pauses == 100) run.Skip();
        };

        await run.RunAsync();

        Assert.Equal([can ? name + " Done" : name + " Failed AppOpen"], Ends(run));
        Assert.Equal(can ? 25 : 100, pauses);
    }

    /// <summary>The run goes ahead without the user there, so the row doesn't tell them to close the app.</summary>
    [Fact]
    public async Task An_app_the_run_does_not_wait_for_is_never_said_to_be_closed_by_hand()
    {
        var app = KillerApps.All.Single(app => app.Name == "KillerMCP");
        var computer = new FakeComputer { Open = { "KillerMCP" }, CanBeAsked = false };
        var run = new InstallRun(new InstallPlan(false, [new AppJob(app, Newest, "v2.0.1", false)]), computer);
        computer.Meanwhile = what => { if (what == "pause") run.AskToClose(); };

        await run.RunAsync();

        Assert.False(run.Steps[0].OnlyByHand);
        Assert.Equal(["KillerMCP Done"], Ends(run));
    }

    /// <summary>A program that runs as administrator doesn't take the question from one that doesn't.</summary>
    [Fact]
    public async Task An_app_that_cannot_be_asked_says_that_only_the_user_can_close_it()
    {
        var computer = new FakeComputer { Open = { "Mine", "Next" }, CanBeAsked = false };
        var run = new InstallRun(new InstallPlan(false, [Job("Mine"), Job("Next")]), computer);
        var said = new List<string>();
        int pauses = 0;
        run.Steps[0].PropertyChanged += (_, _) => said.Add($"{run.Steps[0].State} {run.Steps[0].OnlyByHand}");
        computer.Meanwhile = what =>
        {
            if (what != "pause") return;
            if (++pauses == 2) run.AskToClose();
            if (pauses == 4) computer.Open.Remove("Mine");
            if (pauses == 5) { Assert.False(run.Steps[1].OnlyByHand); computer.Open.Clear(); }
        };

        await run.RunAsync();

        Assert.Contains("AppOpen False", said);
        Assert.Contains("AppOpen True", said);
        Assert.Equal(["Mine Done", "Next Done"], Ends(run));
    }

    /// <summary>The old version runs on until the app is started again.</summary>
    [Theory]
    [InlineData("stays", true)]
    [InlineData("closes in the end", false)]
    [InlineData("is started again by its installer", false)]
    public async Task An_app_that_was_updated_under_its_running_copy_says_so(string what, bool old)
    {
        var computer = new FakeComputer { Open = { "KillerShell" } };
        var run = new InstallRun(new InstallPlan(false, [new AppJob(KillerApps.All.Single(app => app.Name == "KillerShell"), Newest, "v2.0.1", false)]), computer);
        computer.Meanwhile = now =>
        {
            if (now == "pause") run.AskToClose();
            if (now != "install KillerShell") return;
            if (what.StartsWith("closes")) computer.Open.Clear();
            if (what.StartsWith("is")) computer.Program = 2;
        };

        await run.RunAsync();

        Assert.Equal(["KillerShell Done"], Ends(run));
        Assert.Equal(old, run.Steps[0].OldOneRuns);
    }

    /// <summary>A package manager fetches and checks its packages itself, and it replaces a program that runs.</summary>
    [Fact]
    public async Task A_package_is_not_downloaded_here_and_its_running_copy_need_not_close()
    {
        var computer = new FakeComputer { Open = { "Pack" } };
        var package = new KillerApp("Pack", "pack.deb", "text", IsPackage: true, OldOneRunsOn: true);
        int pauses = 0;
        computer.Meanwhile = what => { if (what == "pause" && ++pauses == 3) computer.Open.Clear(); };

        var run = await Run(computer, net10: false, new AppJob(package, Newest, "v2.0.1", Everyone: true));

        Assert.Equal(["Pack Done"], Ends(run));
        Assert.Equal(["ask", "elevated Pack", "finish Pack", "permission over"], computer.Did.Where(what => what != "pause"));
        Assert.Equal(0, pauses);
        Assert.True(run.Steps[0].OldOneRuns);
    }

    [Fact]
    public async Task A_new_package_goes_through_the_one_question()
    {
        var computer = new FakeComputer();
        var package = new KillerApp("Pack", "pack.deb", "text", IsPackage: true, OldOneRunsOn: true);
        var run = new InstallRun(new InstallPlan(false, [new AppJob(package, Newest, "v2.0.1", Everyone: true, IsNew: true)]), computer);

        await run.RunAsync();

        Assert.Equal(["Pack Done"], Ends(run));
    }

    /// <summary>KillerMCP on Linux is connected in the user's own account, after its package is in.</summary>
    [Fact]
    public async Task An_app_that_is_in_and_not_connected_is_done_and_says_so()
    {
        var computer = new FakeComputer { NotFinished = { "One" } };

        var run = await Run(computer, net10: false, Job("One"), Job("Two"));

        Assert.Equal(["One Done", "Two Done"], Ends(run));
        Assert.True(run.Steps[0].NotConnected);
        Assert.False(run.Steps[1].NotConnected);
    }

    [Fact]
    public async Task Stop_ends_the_downloads_and_starts_no_installer()
    {
        var computer = new FakeComputer();
        var run = new InstallRun(new InstallPlan(false, [Job("One"), Job("Two")]), computer);
        computer.Meanwhile = what => { if (what == "get One") run.Stop(); };

        await run.RunAsync();

        Assert.Equal(["One Failed Stopped", "Two Failed Stopped"], Ends(run));
        Assert.Equal(["get One"], computer.Did);
    }

    [Fact]
    public async Task Stop_lets_a_running_installer_finish()
    {
        var computer = new FakeComputer();
        var run = new InstallRun(new InstallPlan(false, [Job("One"), Job("Two")]), computer);
        computer.Meanwhile = what => { if (what == "install One") run.Stop(); };

        await run.RunAsync();

        Assert.Equal(["One Done", "Two Failed Stopped"], Ends(run));
    }

    /// <summary>The box fills in this order, and only with these.</summary>
    [Fact]
    public async Task The_run_names_what_it_installed_in_the_order_it_finished()
    {
        var computer = new FakeComputer { HasNet10 = false, ExitCodes = { ["Bad"] = 1 } };
        var run = new InstallRun(new InstallPlan(true, [Job("First"), Job("Bad"), Job("Ours", everyone: true), Job("Last", net10: true)]), computer);
        computer.Versions[("Ours", true)] = "2.0.0";
        var along = new List<string>();
        computer.Meanwhile = what => { if (what.StartsWith("install ") || what.StartsWith("elevated ")) along.Add(string.Join(" ", run.Installed.Select(app => app.Name))); };

        await run.RunAsync();

        Assert.Equal(["Ours", "First", "Last"], run.Installed.Select(app => app.Name));
        Assert.Equal(["", "", "Ours", "Ours First", "Ours First"], along);
    }

    [Fact]
    public async Task A_new_app_for_everyone_goes_through_the_question_and_a_removed_one_does_not_come_back()
    {
        var computer = new FakeComputer();
        var run = new InstallRun(new InstallPlan(false, [Job("New", everyone: true) with { IsNew = true }, Job("Gone", everyone: true)]), computer);

        await run.RunAsync();

        Assert.Equal(["New Done", "Gone Failed Failed"], Ends(run));
        Assert.Equal("2.0.1", computer.DisplayVersion("New", everyone: true));
        Assert.DoesNotContain("elevated Gone", computer.Did);
    }

    private static FakeComputer Twice(string everyone = "2.0.0") =>
        new() { Versions = { [("Both", true)] = everyone, [("Both", false)] = "1.9.0" } };

    private static AppJob KeepOne(bool isCurrent = false) => Job("Both", everyone: true) with { KeepsOne = true, IsCurrent = isCurrent };

    private static async Task<InstallRun> Run(FakeComputer computer, AppJob job)
    {
        var run = new InstallRun(new InstallPlan(false, [job]), computer);
        await run.RunAsync();
        return run;
    }

    [Fact]
    public async Task The_copy_for_everyone_is_updated_first_and_the_settings_outlive_the_other_one()
    {
        var computer = Twice();

        Assert.Equal(["Both Done"], Ends(await Run(computer, KeepOne())));
        Assert.Equal(["get Both", "ask", "save Both", "elevated Both", "remove Both", "put back", "permission over"], computer.Did);
    }

    [Fact]
    public async Task With_a_current_copy_for_everyone_the_other_one_goes_without_a_download_or_a_question()
    {
        var computer = Twice("2.0.1");

        Assert.Equal(["Both Done"], Ends(await Run(computer, KeepOne(isCurrent: true))));
        Assert.Equal(["save Both", "remove Both", "put back"], computer.Did);
    }

    /// <summary>Several installers for everyone take the account's copy out themselves.</summary>
    [Fact]
    public async Task A_copy_that_the_installer_took_out_is_not_removed_again()
    {
        var computer = Twice();
        computer.RemovesTheOther = true;

        Assert.Equal(["Both Done"], Ends(await Run(computer, KeepOne())));
        Assert.DoesNotContain("remove Both", computer.Did);
        Assert.Contains("put back", computer.Did);
    }

    [Fact]
    public async Task Without_the_update_or_the_saved_settings_nothing_is_removed()
    {
        var noUpdate = Twice();
        noUpdate.ExitCodes["Both"] = 1;
        Assert.Equal(["Both Failed Failed"], Ends(await Run(noUpdate, KeepOne())));
        Assert.DoesNotContain("remove Both", noUpdate.Did);

        var noCopy = Twice("2.0.1");
        noCopy.Meanwhile = what => { if (what == "save Both") throw new UnauthorizedAccessException(); };
        Assert.Equal(["Both Failed Failed"], Ends(await Run(noCopy, KeepOne(isCurrent: true))));
        Assert.DoesNotContain("remove Both", noCopy.Did);
    }

    [Fact]
    public async Task A_copy_that_stays_is_said_and_its_settings_are_still_put_back()
    {
        var computer = Twice("2.0.1");
        (computer.Stays, computer.ExitCodes["remove"]) = (true, 1618);

        Assert.Equal(["Both Failed Busy"], Ends(await Run(computer, KeepOne(isCurrent: true))));
        // Its uninstaller may still be at work, and deleting the settings is the last thing some of them do.
        Assert.Contains("put back and keep", computer.Did);
    }

    [Fact]
    public async Task An_update_that_is_in_counts_even_when_the_other_copy_stays()
    {
        var stays = Twice();
        stays.Stays = true;
        var lost = Twice();
        lost.KeptAt = @"C:\saved.reg";
        var current = Twice("2.0.1");
        current.Stays = true;

        Assert.True((await Run(stays, KeepOne())).Steps[0] is { State: StepState.Failed, Updated: true });
        Assert.True((await Run(lost, KeepOne())).Steps[0] is { State: StepState.Failed, Updated: true });
        Assert.False((await Run(current, KeepOne(isCurrent: true))).Steps[0].Updated);
    }

    [Fact]
    public async Task Stop_during_the_update_leaves_the_other_copy_alone()
    {
        var computer = Twice();
        var run = new InstallRun(new InstallPlan(false, [KeepOne()]), computer);
        computer.Meanwhile = what => { if (what == "elevated Both") run.Stop(); };

        await run.RunAsync();

        Assert.Equal(["Both Failed StoppedUpdated"], Ends(run));
        Assert.DoesNotContain("remove Both", computer.Did);
        Assert.Contains("put back", computer.Did);
    }

    [Fact]
    public async Task Settings_that_did_not_come_back_are_said_with_the_place_of_the_saved_ones()
    {
        var computer = Twice("2.0.1");
        computer.KeptAt = @"C:\saved.reg";

        var run = await Run(computer, KeepOne(isCurrent: true));

        Assert.Equal(["Both Failed SettingsSaved"], Ends(run));
        Assert.Equal(@"C:\saved.reg", run.Steps[0].SavedSettings);
        Assert.Empty(run.Installed);
    }

    /// <summary>An uninstaller can't work around a running copy the way an update can.</summary>
    [Fact]
    public async Task A_copy_that_goes_has_to_be_closed_however_long_it_takes()
    {
        var app = KillerApps.All.Single(app => app.Name == "KillerShell");
        var computer = new FakeComputer { Open = { "KillerShell" }, Versions = { [("KillerShell", true)] = "2.0.1", [("KillerShell", false)] = "1.9.0" } };
        var run = new InstallRun(new InstallPlan(false, [new AppJob(app, Newest, "v2.0.1", true) { KeepsOne = true, IsCurrent = true }]), computer);
        int pauses = 0;
        computer.Meanwhile = what =>
        {
            if (what != "pause") return;
            if (++pauses == 2) run.AskToClose();
            if (pauses == 100) run.Skip();
        };

        await run.RunAsync();

        Assert.Equal(["KillerShell Failed AppOpen"], Ends(run));
        Assert.DoesNotContain("remove KillerShell", computer.Did);
    }

    [Fact]
    public async Task What_changed_since_the_choice_is_seen()
    {
        var done = new FakeComputer { Versions = { [("Mine", false)] = "2.0.1" } };
        Assert.Equal(["Mine Done"], Ends(await Run(done, net10: false, Job("Mine"))));
        Assert.DoesNotContain("install Mine", done.Did);

        // Another installer put a copy for everyone there in the meantime.
        var twice = new FakeComputer { Versions = { [("Mine", true)] = "2.0.0" } };
        Assert.Equal(["Mine Failed Failed"], Ends(await Run(twice, net10: false, Job("Mine"))));
        Assert.DoesNotContain("install Mine", twice.Did);
    }
}
