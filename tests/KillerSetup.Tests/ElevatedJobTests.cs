using System.IO;
using KillerSetup.Features.Install;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>What the copy with administrator rights does for whoever talks to it: two kinds of job and nothing else.</summary>
public class ElevatedJobTests
{
    private const string File = @"C:\Users\someone\AppData\Local\Temp\x\KillerNotes.exe";
    private static readonly string Hash = new('a', 64);
    private static readonly ElevatedJob Notes = new("KillerNotes", new Version(2, 0, 1), Hash, File);

    /// <summary>KillerNotes 2.0.0 is there for everyone, and KillerScan only for this account.</summary>
    private static string? Installed(string app, bool everyone) => (app, everyone) switch
    {
        ("KillerNotes", true) => "2.0.0",
        ("KillerScan", false) => "2.0.0",
        _ => null,
    };

    [Fact]
    public void A_job_arrives_as_it_was_sent()
    {
        Assert.Equal(Notes, ElevatedJob.Parse(Notes.ToLine()));
        var net = new ElevatedJob(ElevatedJob.Net10, new Version(10, 0, 16), Hash, @"C:\x\windowsdesktop-runtime-10.0.16-win-x64.exe");
        Assert.Equal(net, ElevatedJob.Parse(net.ToLine()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("KillerNotes")]
    [InlineData("KillerNotes\t2.0.1\tabc\tC:\\x.exe")]
    [InlineData("KillerNotes\ttwo\t{hash}\tC:\\x.exe")]
    [InlineData("KillerNotes\t2.0\t{hash}\tC:\\x.exe")]
    [InlineData("KillerNotes\t2.0.1\t{hash}\tx.exe")]
    [InlineData("KillerNotes\t2.0.1\t{hash}\t\\\\server\\share\\x.exe")]
    [InlineData("KillerNotes\t2.0.1\t{hash}\tC:\\x.exe\t/anything")]
    public void Anything_else_is_not_a_job(string line) => Assert.Null(ElevatedJob.Parse(line.Replace("{hash}", Hash)));

    [Fact]
    public void Only_an_older_copy_for_everyone_may_be_updated()
    {
        Assert.NotNull(Notes.Rule(Installed));
        Assert.Null((Notes with { Version = new Version(2, 0, 0) }).Rule(Installed));
        Assert.Null((Notes with { Version = new Version(1, 9, 0) }).Rule(Installed));
        Assert.Null((Notes with { What = "KillerScan" }).Rule(Installed));
        Assert.Null((Notes with { What = "KillerPDF" }).Rule(Installed));
        Assert.Null((Notes with { What = "notepad" }).Rule(Installed));
        Assert.Null((Notes with { What = ElevatedJob.Net10, Version = new Version(9, 0, 1) }).Rule(Installed));
    }

    [Fact]
    public void A_new_app_is_refused_unless_the_one_who_asks_is_always_an_administrator()
    {
        var pdf = Notes with { What = "KillerPDF" };

        Assert.Null(pdf.Rule(Installed));
        Assert.NotNull(pdf.Rule(Installed, newApps: true));
        // Even then there is no second copy beside the account's own, no older version, and no other program.
        Assert.Null((Notes with { What = "KillerScan" }).Rule(Installed, newApps: true));
        Assert.Null((Notes with { Version = new Version(1, 9, 0) }).Rule(Installed, newApps: true));
        Assert.Null((Notes with { What = "notepad" }).Rule(Installed, newApps: true));

        foreach (bool always in new[] { false, true })
        {
            var answers = new StringWriter();
            ElevatedJob.Serve(new StringReader(pdf.ToLine() + "\n"), answers, Installed, (_, _) => 0, always);
            Assert.Equal(always ? "0" : "1625", answers.ToString().Trim());
        }
    }

    [Fact]
    public void The_rule_is_the_one_for_that_very_file()
    {
        const string us = "CN=Open Source Developer Stephen Riley, C=US";
        var rule = Notes.Rule(Installed)!;

        Assert.True(rule(new(true, us, "KillerNotes.exe", new Version(2, 0, 1, 0))));
        Assert.False(rule(new(true, us, "KillerScan.exe", new Version(2, 0, 1, 0))));
        Assert.False(rule(new(true, us, "KillerNotes.exe", new Version(2, 0, 2, 0))));
        Assert.False(rule(new(false, us, "KillerNotes.exe", new Version(2, 0, 1, 0))));
    }

    [Fact]
    public void Each_line_gets_one_answer_and_a_wrong_one_starts_nothing()
    {
        var ran = new List<string>();
        var answers = new StringWriter();

        ElevatedJob.Serve(new StringReader(Notes.ToLine() + "\nformat C:\n" + (Notes with { What = "KillerScan" }).ToLine() + "\n"), answers, Installed,
            (job, _) => { ran.Add(job.What); return 7; });

        Assert.Equal(["7", "1625", "1625"], answers.ToString().Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal(["KillerNotes"], ran);
    }
}
