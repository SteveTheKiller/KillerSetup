using KillerSetup.Features.AiApps;
using KillerSetup.Features.Catalog;
using KillerSetup.Features.Wizard;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>What KillerMCP says about the AI apps, and when its tile has the button for them.</summary>
public class AiAppsTests
{
    private static string Answer(params (string Name, string State)[] apps) =>
        "{\"formatVersion\":1,\"version\":\"2.1.0\",\"apps\":[" + string.Join(",", apps.Select(app => $$"""{"name":"{{app.Name}}","state":"{{app.State}}","offer":false,"note":{{(app.State == "needsAttention" ? "\"Look here.\"" : "null")}}}""")) + "]}";

    [Fact]
    public async Task Installed_apps_come_first_and_both_groups_go_from_A_to_Z()
    {
        string? asked = null;
        var apps = await new KillerMcpApps(arguments => { asked = arguments; return Task.FromResult((0, Answer(("Windsurf", "connected"), ("GitHub Copilot", "notInstalled"), ("Codex", "needsAttention"), ("Cursor", "notConnected"), ("Claude Desktop", "connected"), ("Claude Code", "notInstalled"), ("Antigravity", "notConnected"), ("Gemini CLI", "connected")), "")); }).StatusAsync();

        Assert.Equal("status --json", asked);
        Assert.Equal(["Antigravity", "Claude Desktop", "Codex", "Cursor", "Gemini CLI", "Windsurf", "Claude Code", "GitHub Copilot"], apps.Select(app => app.Name));
        Assert.Equal("Look here.", apps[2].Note);
        Assert.Null(apps[0].Note);
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{\"apps\":[]}")]
    [InlineData("{\"formatVersion\":2,\"apps\":[]}")]
    [InlineData("{\"formatVersion\":1,\"apps\":{}}")]
    [InlineData("{\"formatVersion\":1,\"apps\":[{\"name\":\"Codex\",\"state\":\"later\"}]}")]
    [InlineData("{\"formatVersion\":1,\"apps\":[{\"name\":\"Codex\",\"state\":\"7\"}]}")]
    [InlineData("{\"formatVersion\":1,\"apps\":[{\"name\":\"Codex --all\",\"state\":\"connected\"}]}")]
    public async Task An_answer_it_does_not_know_is_no_answer(string answer) =>
        Assert.Null((await Assert.ThrowsAsync<AiAppsException>(() => new KillerMcpApps(_ => Task.FromResult((0, answer, ""))).StatusAsync())).Reason);

    [Fact]
    public async Task A_change_names_the_app_and_passes_on_why_it_failed()
    {
        var asked = new List<string>();
        var apps = new KillerMcpApps(arguments => { asked.Add(arguments); return Task.FromResult(asked.Count < 3 ? (0, "Done.", "") : asked.Count == 3 ? (1, "", " Cursor's settings have comments.\r\n") : (1, "", "")); });

        await apps.ChangeAsync("Claude Code", connect: true);
        await apps.ChangeAsync("Cursor", connect: false);
        Assert.Equal(["connect Claude Code", "disconnect Cursor"], asked);
        Assert.Equal("Cursor's settings have comments.", (await Assert.ThrowsAsync<AiAppsException>(() => apps.ChangeAsync("Cursor", true))).Reason);
        Assert.Null((await Assert.ThrowsAsync<AiAppsException>(() => apps.ChangeAsync("Cursor", true))).Reason);
    }

    [Fact]
    public async Task A_refusal_to_list_the_apps_says_why()
    {
        var apps = new KillerMcpApps(_ => Task.FromResult((11, "", "Run this again without sudo.\n")));
        Assert.Equal("Run this again without sudo.", (await Assert.ThrowsAsync<AiAppsException>(apps.StatusAsync)).Reason);
    }

    /// <summary>A harmless program stands in for KillerMCP and writes the bytes that KillerMCP writes.</summary>
    [Fact]
    public void A_reason_keeps_the_letters_of_a_name()
    {
        const string reason = "The folder of J\u00fcrgen \u0416\u0435\u043d\u044f \u0141ucja";
        string file = Path.GetTempFileName();
        var console = Console.OutputEncoding;
        try
        {
            // The console of a test run may be UTF-8 already. KillerSetup's window has none, and Windows' own code page counts then.
            try { Console.OutputEncoding = System.Text.Encoding.GetEncoding("iso-8859-1"); } catch (IOException) { }
            File.WriteAllBytes(file, System.Text.Encoding.UTF8.GetBytes(reason));
            bool windows = Path.DirectorySeparatorChar == '\\';
            var (exit, answer, complaint) = windows
                ? KillerMcpApps.Run(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /c type \"" + file + "\" 1>&2")
                : KillerMcpApps.Run("/bin/sh", "-c \"cat '" + file + "' >&2\"");
            Assert.Equal((0, "", reason), (exit, answer, complaint));
        }
        finally
        {
            try { Console.OutputEncoding = console; } catch (IOException) { }
            File.Delete(file);
        }
    }

    /// <summary>KillerMCP as the test wants it: each change ends when the test says so.</summary>
    private sealed class HeldApps : IAiApps
    {
        public List<string> Asked { get; } = [];
        public TaskCompletionSource<bool> Change { get; private set; } = new();
        public AiAppState State { get; set; } = AiAppState.NotConnected;

        public Task<IReadOnlyList<AiApp>> StatusAsync()
        {
            Asked.Add("status");
            return Task.FromResult<IReadOnlyList<AiApp>>([new("Codex", State, null), new("Cursor", AiAppState.Connected, null)]);
        }

        public Task ChangeAsync(string app, bool connect)
        {
            Asked.Add("change " + app);
            Change = new();
            return Change.Task;
        }
    }

    [Fact]
    public async Task Coming_back_during_a_change_waits_for_it_and_then_asks()
    {
        var (apps, changes) = (new HeldApps(), new AiAppChanges());
        var change = changes.ChangeAsync(apps, "Codex", connect: true, stays: () => false);
        var status = changes.StatusAsync(apps);
        Assert.Equal(["change Codex"], apps.Asked);

        apps.State = AiAppState.Connected;
        apps.Change.SetResult(true);
        Assert.Equal(AiAppState.Connected, (await status)[0].State);
        Assert.Null(await change);
        Assert.Null(changes.Missed(await status));
    }

    [Fact]
    public async Task A_change_that_failed_after_the_user_left_is_told_once()
    {
        var (apps, changes) = (new HeldApps(), new AiAppChanges());
        var change = changes.ChangeAsync(apps, "Codex", connect: true, stays: () => false);
        var status = changes.StatusAsync(apps);
        apps.Change.SetException(new AiAppsException("Codex didn't start."));

        var found = await status;
        Assert.Equal(("Codex", "Codex didn't start."), changes.Missed(found));
        Assert.Null(changes.Missed(found));
        Assert.Equal("Codex didn't start.", (await change)!.Reason);
    }

    [Theory]
    [InlineData(true, AiAppState.NotConnected)]    // the page that is still up has said it
    [InlineData(false, AiAppState.Connected)]      // it is what was asked for after all
    public async Task A_failure_that_needs_no_word_is_not_told_later(bool stays, AiAppState now)
    {
        var (apps, changes) = (new HeldApps { State = now }, new AiAppChanges());
        var change = changes.ChangeAsync(apps, "Codex", connect: true, () => stays);
        apps.Change.SetException(new AiAppsException("Codex didn't start."));
        await change;

        Assert.Null(changes.Missed(await changes.StatusAsync(apps)));
    }

    [Theory]
    [InlineData("KillerMCP", "2.1.0", true)]
    [InlineData("KillerMCP", "2.2.0", true)]
    [InlineData("KillerMCP", "2.0.2", false)]
    [InlineData("KillerMCP", null, false)]
    [InlineData("KillerPDF", "2.1.0", false)]
    public void Only_a_KillerMCP_that_can_answer_has_the_button(string name, string? version, bool has)
    {
        var row = new AppChoice(new KillerApp(name, name + ".exe", "text"));
        Assert.False(row.CanConnectAiApps);

        row.Found(version is null ? [] : [new InstalledCopy(new Version(version), false)]);
        Assert.Equal(has, row.CanConnectAiApps);

        // The apps are those of another person, or KillerMCP would refuse the rights this program has.
        row.Found(version is null ? [] : [new InstalledCopy(new Version(version), false)], new Computer(true, true, IsElevated: true));
        Assert.False(row.CanConnectAiApps);
    }
}
