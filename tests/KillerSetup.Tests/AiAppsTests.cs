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

    /// <summary>A KillerMCP that can't tell in parts what the user has to do takes --json for a part of the app's name.</summary>
    [Fact]
    public async Task A_change_names_the_app_and_passes_on_why_it_failed()
    {
        var asked = new List<string>();
        string? complaint = null;
        var apps = new KillerMcpApps(arguments =>
        {
            asked.Add(arguments);
            return Task.FromResult(arguments.EndsWith("--json") ? (1, "", "KillerMCP can connect Codex and Cursor.") : complaint is null ? (0, "Done.", "") : (1, "", complaint));
        });

        await apps.ChangeAsync("Claude Code", connect: true);
        await apps.ChangeAsync("Cursor", connect: false);
        Assert.Equal(["connect Claude Code --json", "connect Claude Code", "disconnect Cursor --json", "disconnect Cursor"], asked);

        complaint = " Cursor's settings have comments.\r\n";
        var refusal = await Assert.ThrowsAsync<AiAppsException>(() => apps.ChangeAsync("Cursor", true));
        Assert.Equal("Cursor's settings have comments.", refusal.Reason);
        Assert.Null(refusal.Step);
        complaint = "";
        Assert.Null((await Assert.ThrowsAsync<AiAppsException>(() => apps.ChangeAsync("Cursor", true))).Reason);
    }

    private static readonly string Settings = Path.DirectorySeparatorChar == '\\' ? "D:\\Profile \u00fc\\.cursor\\mcp.json" : "/profile \u00fc/.cursor/mcp.json";
    private const string Entry = "\"killermcp\": {\n  \"command\": \"KillerMCP.exe\"\n}";

    private static string Fields(params (string Name, string? Value)[] fields) => string.Concat(fields.Select(field => ",\"" + field.Name + "\":" + System.Text.Json.JsonSerializer.Serialize(field.Value)));

    private static async Task<AiStep?> StepIn(string fields)
    {
        string answer = "{\"formatVersion\":1,\"apps\":[{\"name\":\"Cursor\",\"state\":\"notConnected\",\"offer\":false,\"note\":\"Look here.\"" + fields + "}]}";
        var app = Assert.Single(await new KillerMcpApps(_ => Task.FromResult((0, answer, ""))).StatusAsync());
        Assert.Equal("Look here.", app.Note);
        return app.Step;
    }

    [Fact]
    public async Task An_app_says_in_parts_what_the_user_has_to_do()
    {
        Assert.Equal(new AiStep(AiStepKind.Add, Settings, "killermcp", Entry), await StepIn(Fields(("reason", "comments"), ("action", "add"), ("settings", Settings), ("entryName", "killermcp"), ("entry", Entry))));
        Assert.Equal(new AiStep(AiStepKind.Replace, Settings, "killertools", Entry), await StepIn(Fields(("reason", "comments"), ("action", "replace"), ("settings", Settings), ("entryName", "killertools"), ("entry", Entry))));
        Assert.Equal(new AiStep(AiStepKind.Run, null, null, "codex mcp add killermcp"), await StepIn(Fields(("reason", "codexNotFound"), ("action", "run"), ("command", "codex mcp add killermcp"))));
    }

    [Fact]
    public async Task What_it_does_not_know_or_lacks_a_part_leaves_only_the_note()
    {
        Assert.Null(await StepIn(""));
        Assert.Null(await StepIn(Fields(("reason", "locked"), ("action", "add"), ("settings", Settings), ("entryName", "killermcp"), ("entry", Entry))));
        Assert.Null(await StepIn(Fields(("reason", "comments"), ("action", "merge"), ("settings", Settings), ("entryName", "killermcp"), ("entry", Entry))));
        Assert.Null(await StepIn(Fields(("reason", "comments"), ("action", "add"), ("settings", Settings), ("entryName", "killermcp"))));
        Assert.Null(await StepIn(Fields(("reason", "comments"), ("action", "remove"), ("settings", Settings), ("entryName", null))));
        Assert.Null(await StepIn(",\"reason\":\"codexNotFound\",\"action\":\"run\",\"command\":7"));
    }

    /// <summary>The path comes from another program, and nothing but a settings file is ever opened.</summary>
    [Theory]
    [InlineData("mcp.json")]
    [InlineData("C:\\Tools\\run.exe")]
    [InlineData("/usr/share/applications/run.desktop")]
    [InlineData("https://example.com/mcp.json")]
    [InlineData("C:\\a|b\\mcp.txt")]
    public async Task Only_a_settings_file_can_be_opened(string settings) => Assert.Equal(new AiStep(AiStepKind.Add, null, "killermcp", Entry),
        await StepIn(Fields(("reason", "comments"), ("action", "add"), ("settings", settings), ("entryName", "killermcp"), ("entry", Entry))));

    [Fact]
    public async Task A_refused_change_says_in_parts_what_the_user_has_to_do()
    {
        var asked = new List<string>();
        string answer = "";
        var apps = new KillerMcpApps(arguments => { asked.Add(arguments); return Task.FromResult((1, "{\"formatVersion\":1,\"done\":false" + answer + "}", "It was left alone.\n")); });

        answer = Fields(("reason", "comments"), ("action", "remove"), ("settings", Settings), ("entryName", "killermcp"));
        var refusal = await Assert.ThrowsAsync<AiAppsException>(() => apps.ChangeAsync("Cursor", connect: false));
        Assert.Equal("It was left alone.", refusal.Reason);
        Assert.Equal(new AiStep(AiStepKind.Remove, Settings, "killermcp", null), refusal.Step);

        string toml = Path.ChangeExtension(Settings, ".toml");
        answer = Fields(("reason", "customized"), ("action", "edit"), ("settings", toml), ("entryName", "killermcp"));
        Assert.Equal(new AiStep(AiStepKind.Edit, toml, "killermcp", null), (await Assert.ThrowsAsync<AiAppsException>(() => apps.ChangeAsync("Codex", connect: true))).Step);

        answer = Fields(("note", "Codex was not found on this computer."));
        Assert.Null((await Assert.ThrowsAsync<AiAppsException>(() => apps.ChangeAsync("Codex", connect: true))).Step);

        // An answer it can read is the last word, so it asks only once each time.
        Assert.Equal(["disconnect Cursor --json", "connect Codex --json", "connect Codex --json"], asked);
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
        public AiAppsException? Refusal { get; set; }

        public Task<IReadOnlyList<AiApp>> StatusAsync()
        {
            Asked.Add("status");
            if (Refusal is not null) throw Refusal;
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
        Assert.Null((await change).Failure);
        Assert.Null(changes.Missed(await status));
    }

    /// <summary>KillerMCP can say that it is done while the app's settings file stays as it was.</summary>
    [Theory]
    [InlineData(AiAppState.NotConnected)]
    [InlineData(AiAppState.Connected)]
    public async Task After_a_change_every_app_stands_where_its_settings_say(AiAppState inTheFile)
    {
        var (apps, changes) = (new HeldApps(), new AiAppChanges());
        var change = changes.ChangeAsync(apps, "Codex", connect: true, stays: () => true);
        apps.State = inTheFile;
        apps.Change.SetResult(true);

        var (failure, found) = await change;
        Assert.Null(failure);
        Assert.Equal([new AiApp("Codex", inTheFile, null), new AiApp("Cursor", AiAppState.Connected, null)], found);
    }

    [Fact]
    public async Task When_nobody_can_look_after_a_change_no_state_is_claimed()
    {
        var (apps, changes) = (new HeldApps { Refusal = new("Try again later.") }, new AiAppChanges());
        var change = changes.ChangeAsync(apps, "Codex", connect: true, stays: () => true);
        apps.Change.SetResult(true);

        var (failure, found) = await change;
        Assert.Same(apps.Refusal, failure);
        Assert.Null(found);
    }

    [Fact]
    public async Task A_change_that_failed_after_the_user_left_is_told_once()
    {
        var (apps, changes) = (new HeldApps(), new AiAppChanges());
        var change = changes.ChangeAsync(apps, "Codex", connect: true, stays: () => false);
        var status = changes.StatusAsync(apps);
        var failure = new AiAppsException("Codex didn't start.", new AiStep(AiStepKind.Run, null, null, "codex mcp add killermcp"));
        apps.Change.SetException(failure);

        var found = await status;
        Assert.Equal(("Codex", failure), changes.Missed(found));
        Assert.Null(changes.Missed(found));
        Assert.Same(failure, (await change).Failure);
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

    /// <summary>It only looks. A step the user hasn't done yet leaves the app where it was.</summary>
    [Fact]
    public async Task Checking_again_finds_what_the_user_has_changed_and_changes_nothing_itself()
    {
        var (apps, changes) = (new HeldApps(), new AiAppChanges());
        var known = (await changes.StatusAsync(apps))[0];
        Assert.Null(await changes.CheckAsync(apps, known));

        apps.State = AiAppState.Connected;
        Assert.Equal(new AiApp("Codex", AiAppState.Connected, null), await changes.CheckAsync(apps, known));
        Assert.Equal(["status", "status", "status"], apps.Asked);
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
