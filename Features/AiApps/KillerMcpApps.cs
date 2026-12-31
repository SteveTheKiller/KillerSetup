using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace KillerSetup.Features.AiApps;

/// <summary>Where an AI app stands with KillerMCP. All but NotInstalled are on this computer.</summary>
public enum AiAppState { Connected, NotConnected, NeedsAttention, NotInstalled }

/// <summary>One AI app and where it stands with KillerMCP.</summary>
/// <param name="Note">Why it needs a look, in KillerMCP's own words, which are English.</param>
public sealed record AiApp(string Name, AiAppState State, string? Note);

/// <summary>KillerMCP didn't do it.</summary>
/// <param name="reason">What it said, or null when it said nothing that can be read.</param>
public sealed class AiAppsException(string? reason = null) : Exception(reason)
{
    public string? Reason { get; } = reason;
}

/// <summary>The AI apps on this computer. Every call that doesn't work throws an AiAppsException.</summary>
public interface IAiApps
{
    Task<IReadOnlyList<AiApp>> StatusAsync();
    Task ChangeAsync(string app, bool connect);
}

/// <summary>Asks the installed KillerMCP, whose own program is the only one that changes the apps' settings.</summary>
/// <param name="run">Runs that program with a command and gives its exit code, its answer and its complaint.</param>
internal sealed class KillerMcpApps(Func<string, Task<(int Exit, string Answer, string Complaint)>> run) : IAiApps
{
    /// <summary>The first KillerMCP whose program lists the apps and changes one at a time.</summary>
    internal static readonly Version First = new(2, 1, 0);

    // It starts Codex and other programs of its own, each with a time limit.
    private const int Patience = 180_000;

    /// <param name="program">A whole path, or null when KillerMCP can't be found.</param>
    internal static KillerMcpApps At(string? program) => new(arguments => Task.Run(() => Run(program, arguments)));

    public async Task<IReadOnlyList<AiApp>> StatusAsync() => Read(await Ask("status --json"));

    public Task ChangeAsync(string app, bool connect) => Ask((connect ? "connect " : "disconnect ") + app);

    private async Task<string> Ask(string arguments)
    {
        var (exit, answer, complaint) = await run(arguments);
        return exit == 0 ? answer : throw new AiAppsException(complaint.Trim() is { Length: > 0 } reason ? reason : null);
    }

    private static IReadOnlyList<AiApp> Read(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.GetProperty("formatVersion").GetInt32() != 1) throw new AiAppsException();
            // The installed ones first, whatever their state, and each group from A to Z.
            return [.. root.GetProperty("apps").EnumerateArray().Select(One).OrderBy(app => app.State == AiAppState.NotInstalled).ThenBy(app => app.Name, StringComparer.OrdinalIgnoreCase)];
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { throw new AiAppsException(); }
    }

    private static AiApp One(JsonElement app)
    {
        // The name goes back to the program in a command, so it is letters, digits and single spaces.
        string name = app.GetProperty("name").GetString() ?? "";
        if (name.Length == 0 || name.Split(' ').Any(word => word.Length == 0 || !word.All(letter => letter < 128 && char.IsLetterOrDigit(letter)))) throw new AiAppsException();
        var state = app.GetProperty("state").GetString() switch
        {
            "connected" => AiAppState.Connected,
            "notConnected" => AiAppState.NotConnected,
            "needsAttention" => AiAppState.NeedsAttention,
            "notInstalled" => AiAppState.NotInstalled,
            _ => throw new AiAppsException(),
        };
        return new(name, state, app.TryGetProperty("note", out var note) && note.ValueKind == JsonValueKind.String ? note.GetString() : null);
    }

    internal static (int Exit, string Answer, string Complaint) Run(string? program, string arguments)
    {
        if (program is null) throw new AiAppsException();
        try
        {
            using var process = Process.Start(new ProcessStartInfo(program, arguments)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            }) ?? throw new AiAppsException();
            Task<string> answer = process.StandardOutput.ReadToEndAsync(), complaint = process.StandardError.ReadToEndAsync();
            // It is never stopped halfway, because it may be writing an app's settings.
            if (!process.WaitForExit(Patience)) throw new AiAppsException();
            return (process.ExitCode, answer.GetAwaiter().GetResult(), complaint.GetAwaiter().GetResult());
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException or IOException) { throw new AiAppsException(); }
    }
}
