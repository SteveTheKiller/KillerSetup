using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

/// <summary>
/// Nothing that is published may name the person or the computer it was made on. This looks for a personal folder and for
/// the name of the computer the tests run on, in every file Git tracks and in every program of a Release build.
/// The file is the same in every Killer app, so it knows no app's name.
/// </summary>
public class PersonalPathTests
{
    // Names that stand for nobody, for examples in tests and texts, and the ones that Windows and build servers use.
    private static readonly HashSet<string> Examples = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "a b", "b", "me", "someone", "name", "user", "username", "you", "example",
        "admini~1", "administrator", "public", "default", "all users", "runner", "runneradmin",
    };

    // C:\Users\name, /mnt/c/Users/name and /home/name, with single, double or forward slashes. A web address such as
    // example.com/home/page has a letter before its slash. Only plain letters count there, because inside a program anything
    // can stand before the text.
    private static readonly Regex Folder = new(
        @"(?:(?<![a-z])[a-z]:[\\/]+Users|(?<![a-z0-9_.-])/home)[\\/]+(?:(?<n>[\w~.-]+(?: [\w~.-]+)*)(?=[\\/])|(?<n>[\w~.-]+))|/mnt/[a-z]/+Users/+(?<n>[\w~.-]+)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    [Fact]
    public void A_personal_folder_and_the_computers_name_are_found()
    {
        // Put together here, so that this file holds no such folder itself.
        const string users = "Users", home = "home";
        foreach (var text in new[] { $@"C:\{users}\pat\code", $@"""D:\\{users}\\pat\\x""", $"file:///c:/{users}/pat", $"/mnt/c/{users}/pat/x", $"cd /{home}/pat/x", $@"C:\{users}\Pat Doe\x" })
        {
            Assert.NotEmpty(Found(Encoding.UTF8.GetBytes(text), "OFFICE-PC"));
            Assert.NotEmpty(Found(Encoding.Unicode.GetBytes(text), "OFFICE-PC"));
            Assert.NotEmpty(Found([0, 1, 2, .. Encoding.Unicode.GetBytes(text)], "OFFICE-PC"));   // at an odd place in a program
        }
        foreach (var text in new[] { "seen on OFFICE-PC, twice", "office-pc.local" }) Assert.NotEmpty(Found(Encoding.UTF8.GetBytes(text), "OFFICE-PC"));
        foreach (var text in new[] { $@"C:\{users}\someone\x", $@"C:\{users}\a b\x", $@"C:\{users}\%USERNAME%\x", $"/{home}/me/x", $"https://example.com/{home}/pat", $@"C:\{users}\<name>", "OFFICE-PCS" })
            Assert.Empty(Found(Encoding.UTF8.GetBytes(text), "OFFICE-PC"));
    }

    [Fact]
    public void No_tracked_file_names_a_person_or_this_computer()
    {
        var files = Git("ls-files -z").Split(['\0'], StringSplitOptions.RemoveEmptyEntries);
        Assert.True(files.Length > 10, "Git listed no files.");
        Nothing(files.Select(file => Path.Combine(Root, file)).Where(File.Exists));
    }

    [Fact]
    public void No_finished_program_names_a_person_or_this_computer()
    {
        var programs = new List<string>();
        foreach (var project in Git("ls-files -z -- *.csproj").Split(['\0'], StringSplitOptions.RemoveEmptyEntries))
        {
            var text = File.ReadAllText(Path.Combine(Root, project));
            if (text.Contains("Microsoft.NET.Test.Sdk") || project.StartsWith("tests/", StringComparison.OrdinalIgnoreCase)) continue;
            var name = Regex.Match(text, "<AssemblyName>([^<$]+)</AssemblyName>") is { Success: true } own ? own.Groups[1].Value : Path.GetFileNameWithoutExtension(project);
            var output = Path.Combine(Path.GetDirectoryName(Path.Combine(Root, project))!, "bin", "Release");
            if (!Directory.Exists(output)) continue;
            programs.AddRange(Directory.EnumerateFiles(output, name + ".*", SearchOption.AllDirectories)
                .Where(file => Path.GetExtension(file).ToLowerInvariant() is ".exe" or ".dll"));
        }
#if !DEBUG
        // test.ps1 builds the program before the tests, so there has to be one to look into.
        Assert.True(programs.Count > 0, "There is no Release build to look into. Build the program first.");
#endif
        Nothing(programs);
    }

    private static void Nothing(IEnumerable<string> files)
    {
        var found = files.SelectMany(file => Contents(file).SelectMany(part => Found(part.Bytes, Environment.MachineName).Select(hit => $"{part.Name}: {hit}"))).Distinct().ToList();
        Assert.True(found.Count == 0, string.Join(Environment.NewLine, found.Take(40)));
    }

    // A file, and the libraries Costura packed into it.
    private static IEnumerable<(string Name, byte[] Bytes)> Contents(string file)
    {
        var bytes = File.ReadAllBytes(file);
        yield return (file, bytes);
        if (!Latin(bytes).Contains("costura.") || Path.GetExtension(file).ToLowerInvariant() is not (".exe" or ".dll")) yield break;
        var program = Assembly.Load(bytes);
        foreach (var name in program.GetManifestResourceNames().Where(name => name.StartsWith("costura.", StringComparison.Ordinal) && name.EndsWith(".compressed", StringComparison.Ordinal)))
        {
            using var inside = new DeflateStream(program.GetManifestResourceStream(name)!, CompressionMode.Decompress);
            using var whole = new MemoryStream();
            inside.CopyTo(whole);
            yield return ($"{file}, {name}", whole.ToArray());
        }
    }

    // One character for each byte, and the two ways UTF-16 text can lie in a file.
    private static IEnumerable<string> Found(byte[] bytes, string computer)
    {
        // Short names turn up by chance, so in what isn't text the letters' case has to match too.
        var binary = Array.IndexOf(bytes, (byte)0) >= 0;
        var name = computer.Length < 4 ? null : new Regex($"(?<![A-Za-z0-9_]){Regex.Escape(computer)}(?![A-Za-z0-9_])", (binary ? RegexOptions.None : RegexOptions.IgnoreCase) | RegexOptions.CultureInvariant);
        var texts = new List<string> { Latin(bytes) };
        if (binary) texts.AddRange([Encoding.Unicode.GetString(bytes, 0, bytes.Length), Encoding.Unicode.GetString(bytes, 1, bytes.Length - 1)]);
        foreach (var text in texts)
        {
            foreach (Match match in Folder.Matches(text)) if (!Examples.Contains(match.Groups["n"].Value)) yield return match.Value;
            if (name is null) continue;
            foreach (Match match in name.Matches(text)) yield return "this computer's name, " + match.Value;
        }
    }

    private static string Latin(byte[] bytes) => Encoding.GetEncoding(28591).GetString(bytes);

    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            if (Directory.Exists(Path.Combine(folder.FullName, ".git")) || File.Exists(Path.Combine(folder.FullName, ".git"))) return folder.FullName;
        throw new InvalidOperationException("The tests have to run in a Git checkout, because they ask Git for its files.");
    }

    private static string Git(string arguments)
    {
        using var git = Process.Start(new ProcessStartInfo("git", arguments)
        {
            WorkingDirectory = Root, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8,
        })!;
        var answer = git.StandardOutput.ReadToEnd();
        git.WaitForExit();
        Assert.Equal(0, git.ExitCode);
        return answer;
    }
}
