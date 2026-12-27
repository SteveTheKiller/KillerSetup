using System.Globalization;
using System.IO;
using KillerFamily.Deployment;
using KillerSetup.Features.Catalog;

namespace KillerSetup.Features.Install;

/// <summary>
/// One thing for the copy with administrator rights to do: update an app that is there for everyone, or install .NET 10.
/// A new app is accepted only from an administrator's own window, so a standard account can't add one with another person's yes.
/// That copy believes nothing in it. It looks up the installed version itself, and it checks the file's hash, signature,
/// name and version on a copy of its own before it starts it. There is no way to name a program or its arguments.
/// </summary>
public sealed record ElevatedJob(string What, Version Version, string Sha256, string Path)
{
    internal const string Net10 = ".NET 10";

    /// <summary>The name its installer gets in the private folder, from KillerSetup's own list.</summary>
    internal string FileName => What == Net10 ? PackageRules.Net10Name(Version) : KillerApps.All.First(app => app.Name == What).Installer;

    internal string ToLine() => string.Join("\t", What, Version.ToString(3), Sha256, Path);

    internal static ElevatedJob? Parse(string line)
    {
        string[] parts = line.Split('\t');
        return parts.Length == 4 && Version.TryParse(parts[1], out var version) && version.Build >= 0 && version.Revision < 0
            && parts[2].Length == 64 && parts[2].All(Uri.IsHexDigit)
            && parts[3].Length > 3 && char.IsLetter(parts[3][0]) && parts[3].Substring(1, 2) == @":\"
            ? new(parts[0], version, parts[2], parts[3]) : null;
    }

    /// <summary>What the file has to be, or null when this may not be done at all.</summary>
    /// <param name="installed">The version Windows lists for an app, for everyone or for this account.</param>
    /// <param name="newApps">An app that isn't there may be installed too. Only for a caller that has administrator rights anyway.</param>
    internal Func<PackageFile, bool>? Rule(Func<string, bool, string?> installed, bool newApps = false)
    {
        if (What == Net10) return Version is { Major: 10, Minor: 0 } ? file => PackageRules.IsNet10(file, Version) : null;
        if (KillerApps.All.FirstOrDefault(app => app.Name == What) is not { } app) return null;
        var copies = InstalledCopies.Find(app.Name, installed);
        return copies.Any(copy => copy.AllUsers && copy.Version < Version) || newApps && copies.Count == 0
            ? file => PackageRules.IsRelease(file, app, Version) : null;
    }

    /// <summary>Answers each line with an exit code until the other side is gone.</summary>
    internal static void Serve(TextReader jobs, TextWriter answers, Func<string, bool, string?> installed, Func<ElevatedJob, Func<PackageFile, bool>, int> install, bool newApps = false)
    {
        while (jobs.ReadLine() is { } line)
        {
            int code = Parse(line) is { } job && job.Rule(installed, newApps) is { } rule ? install(job, rule) : InstallerExitCodes.SecurityRejected;
            answers.WriteLine(code.ToString(CultureInfo.InvariantCulture));
            answers.Flush();
        }
    }
}
