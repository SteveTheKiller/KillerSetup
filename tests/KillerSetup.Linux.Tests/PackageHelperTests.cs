using KillerSetup.Features.Catalog;
using KillerSetup.Features.Install;
using KillerSetup.Packages;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>The conversation with the helper that installs packages as root. Here its answers are written down before.</summary>
public class PackageHelperTests
{
    private static AppJob Job(string name) => new(LinuxApps.For(PackageKind.Deb).Single(app => app.Name == name), new Version(2, 0, 1), "v2.0.1", Everyone: true, IsNew: true);

    private sealed class Ended(int code, params string[] answers) : IHelperProcess
    {
        public readonly StringWriter Asked = new() { NewLine = "\n" };
        public TextReader Answers { get; } = new StringReader(string.Join("\n", answers));
        public TextWriter Requests => Asked;
        public Task<int> ExitCodeAsync() => Task.FromResult(code);
        public void Dispose() { }
    }

    [Fact]
    public async Task One_permission_installs_one_package_after_the_other()
    {
        var process = new Ended(0, "ready", "killerpdf 0", "killershot 100");

        using var helper = await PackageHelper.StartAsync(process);

        Assert.Equal(0, await helper.InstallAsync(Job("KillerPDF"), null!));
        Assert.Equal(100, await helper.InstallAsync(Job("KillerShot"), null!));
        Assert.Equal("killerpdf\nkillershot\n", process.Asked.ToString());
    }

    [Theory]
    [InlineData(126, Problem.NoPermission)]   // the question was closed
    [InlineData(127, Problem.NoPermission)]   // the password was wrong, or nothing on this desktop can ask
    [InlineData(1, Problem.Failed)]
    public async Task A_helper_that_never_gets_ready_says_why(int code, Problem problem)
    {
        var error = await Assert.ThrowsAsync<InstallException>(() => PackageHelper.StartAsync(new Ended(code)));

        Assert.Equal(problem, error.Problem);
    }

    [Theory]
    [InlineData("killernotes 0")]   // an answer about another app
    [InlineData("killerpdf")]
    [InlineData("refused 64")]
    public async Task An_answer_that_does_not_fit_is_no_success(string answer)
    {
        using var helper = await PackageHelper.StartAsync(new Ended(0, "ready", answer));

        Assert.NotEqual(0, await helper.InstallAsync(Job("KillerPDF"), null!));
    }

    [Fact]
    public async Task A_helper_that_is_gone_ends_only_that_app_with_a_failure()
    {
        using var helper = await PackageHelper.StartAsync(new Ended(1, "ready"));

        Assert.NotEqual(0, await helper.InstallAsync(Job("KillerPDF"), null!));
    }
}
