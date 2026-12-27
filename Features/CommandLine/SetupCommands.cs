using System.IO;
using KillerSetup.Features.Catalog;
using KillerSetup.Features.Install;
using KillerSetup.Features.Wizard;

namespace KillerSetup.Features.CommandLine;

/// <summary>The computer that a command works on.</summary>
/// <param name="Program">What the user types to start KillerSetup, for the help.</param>
/// <param name="Apps">The apps as this system has them.</param>
/// <param name="HasRights">This terminal has administrator rights, so nothing has to be asked for.</param>
public sealed record CommandComputer(string Program, string Version, IReadOnlyList<KillerApp> Apps, Func<string, bool, string?> Installed,
    IReleases Releases, Computer Here, bool HasRights, Func<IInstallWork> Work);

/// <summary>KillerSetup from a terminal, without its window. It installs with the window's own checks and run. Like the other
/// apps' command lines it is in English, so a script can read it.</summary>
public static class SetupCommands
{
    public const int Success = 0, Nothing = 1, NotUnderstood = 2, Some = 3, NeedsAdministrator = 5, Stopped = 130;

    private const string Everything = "all", Everyone = "--everyone", Quiet = "--quiet";

    /// <param name="window">The switches that go with the window. Anything else is a command, also a misspelled one, so a script
    /// never ends up with a window that nobody sees.</param>
    public static bool IsCommand(IReadOnlyList<string> arguments, params string[] window) =>
        arguments.Count > 0 && !window.Contains(arguments[0], StringComparer.OrdinalIgnoreCase);

    public static async Task<int> RunAsync(IReadOnlyList<string> arguments, CommandComputer computer, TextWriter output, TextWriter error, CancellationToken cancel)
    {
        try
        {
            string command = arguments[0].ToLowerInvariant();
            if (command == "help" || arguments.Any(IsHelp)) { output.WriteLine(Help(computer)); return Success; }
            if (command is "version" or "--version" or "-v" or "/version") { output.WriteLine("KillerSetup " + computer.Version); return Success; }
            if (command is not ("install" or "update" or "list")) throw new UsageException($"There is no command \"{arguments[0]}\". The commands are install, update, list, and help.");

            var (apps, everyone, quiet) = Read(arguments.Skip(1), computer);
            if (command == "list")
                return arguments.Count == 1 ? await ListAsync(computer, output, error, cancel) : throw new UsageException($"list takes nothing after it, and there is \"{arguments[1]}\".");
            if (command == "update" && everyone) throw new UsageException("An update keeps the kind of copy that is there, so it takes no " + Everyone + ".");
            if (command == "install" && apps.Count == 0) throw new UsageException("Say which apps to install, or all. " + Names(computer));
            return await InstallAsync(apps, install: command == "install", everyone, quiet, computer, output, error, cancel);
        }
        catch (UsageException wrong)
        {
            error.WriteLine(wrong.Message);
            error.WriteLine($"Nothing was changed. For help: {computer.Program} help");
            return NotUnderstood;
        }
        catch (OperationCanceledException) { error.WriteLine("Stopped."); return Stopped; }
    }

    private sealed class UsageException(string message) : Exception(message);

    private static bool IsHelp(string argument) => argument.ToLowerInvariant() is "--help" or "-h" or "-?" or "/?" or "/help";
    private static string Names(CommandComputer computer) => "The apps are " + string.Join(", ", computer.Apps.Select(app => app.Name)) + ".";
    private static bool Is(string text, string other) => string.Equals(text, other, StringComparison.OrdinalIgnoreCase);

    private static (List<KillerApp> Apps, bool Everyone, bool Quiet) Read(IEnumerable<string> words, CommandComputer computer)
    {
        var apps = new List<KillerApp>();
        bool everyone = false, quiet = false;
        foreach (string word in words)
        {
            if (Is(word, Everyone)) everyone = true;
            else if (Is(word, Quiet)) quiet = true;
            else if (word.StartsWith("-", StringComparison.Ordinal) || word.StartsWith("/", StringComparison.Ordinal)) throw new UsageException($"There is no switch \"{word}\".");
            else if (Is(word, Everything)) apps.AddRange(computer.Apps);
            else apps.Add(computer.Apps.FirstOrDefault(app => Is(app.Name, word)) ?? throw new UsageException($"There is no app \"{word}\". {Names(computer)}"));
        }
        return ([.. apps.Distinct()], everyone, quiet);
    }

    private static async Task<int> ListAsync(CommandComputer computer, TextWriter output, TextWriter error, CancellationToken cancel)
    {
        List<AppChoice> rows = [.. computer.Apps.Select(app => new AppChoice(app))];
        var failure = await AppCheck.RunAsync(rows, computer.Installed, computer.Releases, computer.Here, cancel);
        void Line(string app, string installed, string newest) => output.WriteLine($"{app,-14}{installed,-16}{newest}");
        Line("App", "Installed", "Newest");
        foreach (var row in rows)
            Line(row.Name, row.Copies.Count == 0 ? "-" : string.Join(", ", row.Copies.Select(copy => copy.Version.ToString(3))),
                row.LatestText ?? (row.State switch { AppState.NoVersion => "no Linux version yet", AppState.NoAppImage => "needs apt, dnf, or zypper", _ => "unknown" }));
        if (failure is null) return Success;
        error.WriteLine("Some versions are unknown: " + Why(failure.Value) + ".");
        return Nothing;
    }

    private static async Task<int> InstallAsync(List<KillerApp> asked, bool install, bool everyone, bool quiet, CommandComputer computer, TextWriter output, TextWriter error, CancellationToken cancel)
    {
        if (everyone && !computer.HasRights && asked.Any(app => !app.IsPackage && !app.OneAccountOnly))
        {
            error.WriteLine("Installing for everyone takes administrator rights. Open a terminal as administrator and run it again. Nothing was changed.");
            return NeedsAdministrator;
        }
        if (asked.Count == 0)
        {
            asked = [.. computer.Apps.Where(app => InstalledCopies.Find(app.Name, computer.Installed).Count > 0)];
            if (asked.Count == 0) { output.WriteLine("No Killer app is installed."); return Success; }
        }

        List<AppChoice> rows = [.. asked.Select(app => new AppChoice(app) { IsWanted = true })];
        var failure = await AppCheck.RunAsync(rows, computer.Installed, computer.Releases, computer.Here, cancel);

        int good = 0, bad = 0, rights = 0;
        void Good(string name, string what) { good++; output.WriteLine($"{name}: {what}"); }
        void Bad(string name, string why) { bad++; output.WriteLine($"{name}: failed, {why}"); }

        var chosen = new List<AppChoice>();
        foreach (var row in rows)
        {
            if (everyone && !row.App.OneAccountOnly) row.WantForEveryone(true);
            if (row.Copies.Count == 0 && !install) Bad(row.Name, "it isn't installed. To install it: " + computer.Program + " install " + row.Name);
            else if (row.Copies.Count > 0 && row.Latest is not null && row.Copies.All(copy => copy.Version >= row.Latest)) Good(row.Name, "up to date, " + row.InstalledText);
            else if (!row.CanChoose) Bad(row.Name, Why(row, failure));
            else if (Lacks(row, quiet, computer) is { } lacks) { rights++; Bad(row.Name, lacks); }
            else { row.IsChosen = true; chosen.Add(row); }
        }

        if (chosen.Count > 0)
        {
            var before = chosen.ToDictionary(row => row.Name, row => row.InstalledText);
            var work = computer.Work();
            try
            {
                var run = new InstallRun(InstallPlan.For(chosen, computer.Here), work) { WaitsForOpenApps = false };
                using var stop = cancel.Register(run.Stop);
                foreach (var step in run.Steps)
                    step.PropertyChanged += (_, change) =>
                    {
                        if (change.PropertyName == nameof(RunStep.Bytes)) return;
                        if (step.State == StepState.Done) Good(step.Name, Done(step, before));
                        // .NET 10 that no app needs any more is no fault.
                        else if (step is { State: StepState.Failed, Problem: not Problem.NotNeeded }) Bad(step.Name, Why(step.Problem!.Value));
                        else if (!quiet && step.State is StepState.Downloading or StepState.Installing) error.WriteLine($"{step.Name}: {(step.State == StepState.Downloading ? "downloading" : "installing")}...");
                    };
                await run.RunAsync();
                if (run.NeedsRestart) output.WriteLine("Restart Windows to finish installing .NET 10.");
            }
            finally { (work as IDisposable)?.Dispose(); }
        }
        return cancel.IsCancellationRequested ? Stopped : bad == 0 ? Success : good > 0 ? Some : rights == bad ? NeedsAdministrator : Nothing;
    }

    /// <summary>What takes administrator rights and may not ask for them here. A terminal can be one that nobody watches, so
    /// Windows' question comes only for .NET 10, which an app for this account alone can need too.</summary>
    private static string? Lacks(AppChoice row, bool quiet, CommandComputer computer)
    {
        if (computer.HasRights) return null;
        if (row.App.IsPackage) return quiet ? "installing a package takes root, and " + Quiet + " doesn't ask. Run it with sudo" : null;
        if (row.ForEveryone) return "it is installed for everyone. Run this in a terminal opened as administrator";
        return quiet && row.App.NeedsNet10 && !computer.Here.HasNet10 ? "it needs .NET 10, which takes administrator rights, and " + Quiet + " doesn't ask for them" : null;
    }

    private static string Done(RunStep step, Dictionary<string, string?> before)
    {
        if (step.Job is not { } job) return "installed";
        string text = (before[step.Name] is { } old ? "updated from " + old + " to " : "installed ") + step.Found?.ToString(3);
        if (step.OldOneRuns) text += ". The old version is still open. Quit the app and start it again";
        return step.NotConnected ? text + ". To connect your AI apps: killermcp-configure register" : text;
    }

    private static string Why(AppChoice row, CheckFailure? failure) => row.State switch
    {
        AppState.NoVersion => "it has no Linux version yet",
        AppState.NoAppImage => "it needs apt, dnf, or zypper",
        AppState.Twice => "it is installed twice. Open KillerSetup without a command and press Keep one",
        AppState.NewNeedsAdmin or AppState.UpdateNeedsAdmin => "it needs an administrator",
        AppState.RunsAsAdministrator => "it is for your account alone, and this terminal has administrator rights. Use a normal terminal"
            + (row.Copies.Count == 0 && !row.App.OneAccountOnly ? ", or add " + Everyone : ""),
        _ => Why(failure ?? CheckFailure.Unreadable),
    };

    private static string Why(CheckFailure failure) => failure switch
    {
        CheckFailure.Offline => "there is no internet connection",
        CheckFailure.Refused => "GitHub isn't answering any more checks from your network right now. Try again in an hour",
        _ => "the newest version couldn't be read",
    };

    private static string Why(Problem problem) => problem switch
    {
        Problem.Offline => "there is no internet connection",
        Problem.Download => "the download didn't work. Try again later",
        Problem.NotVerified => "the downloaded file didn't pass its safety check, so it was not run",
        Problem.DiskFull => "there isn't enough free space on the disk",
        Problem.NoPermission => "it needs an administrator's permission and didn't get it",
        Problem.NoHelper => "this AppImage can't install packages here. Get KillerSetup's .deb or .rpm",
        Problem.AppOpen => "the app is open. Close it and run this again",
        Problem.Busy => "the app is open, or another installation is running",
        Problem.NoNet10 => "it needs .NET 10, which wasn't installed",
        Problem.RunsAsAdministrator => "it is for your account alone, and this terminal has administrator rights",
        Problem.Stopped or Problem.StoppedUpdated => "you stopped it",
        _ => "the installer didn't finish",
    };

    private static string Help(CommandComputer computer)
    {
        string name = computer.Program;
        bool windows = computer.Apps.Any(app => app.NeedsNet10);
        return $"""
            KillerSetup {computer.Version} installs and updates the Killer Tools.
            Without a command it opens its window.

              {name} install APP...   installs these apps, or updates them
              {name} install all      the same for every app
              {name} update           updates the apps you have
              {name} update APP...    updates only these
              {name} list             installed and newest version of each app
              {name} help             this text
              {name} version          KillerSetup's own version

            Apps: {string.Join(", ", computer.Apps.Take(4).Select(app => app.Name))},
                  {string.Join(", ", computer.Apps.Skip(4).Select(app => app.Name))}

            """ + (windows ? """

            Switches:
              --everyone   installs new apps for everyone on this PC. The terminal has to be
                           opened as administrator. Without it they are for your account.
              --quiet      never asks anything and prints only the results. An app that
                           needs .NET 10 then fails if .NET 10 is missing, unless the
                           terminal was opened as administrator.

            """ : """

            Switches:
              --quiet      never asks anything and prints only the results. Where the apps are
                           packages, installing them then takes root, so run it with sudo.

            """) + """

            It never closes an open app. One that can't be updated while open is skipped.

            Exit codes: 0 everything is installed, 1 nothing was, 2 the command wasn't
            understood, 3 some apps failed, 5 it needs administrator rights, 130 stopped.
            """;
    }
}
