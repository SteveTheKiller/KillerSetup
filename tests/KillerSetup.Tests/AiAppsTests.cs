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
    public async Task The_apps_go_by_state_and_then_by_name()
    {
        string? asked = null;
        var apps = await new KillerMcpApps(arguments => { asked = arguments; return Task.FromResult((0, Answer(("Codex", "needsAttention"), ("Windsurf", "notInstalled"), ("Cursor", "notConnected"), ("Claude Desktop", "connected"), ("Antigravity", "notConnected"), ("Claude Code", "connected")), "")); }).StatusAsync();

        Assert.Equal("status --json", asked);
        Assert.Equal(["Claude Code", "Claude Desktop", "Antigravity", "Cursor", "Codex", "Windsurf"], apps.Select(app => app.Name));
        Assert.Equal("Look here.", apps[4].Note);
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
