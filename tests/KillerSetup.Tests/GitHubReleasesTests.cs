using System.Net;
using KillerSetup.Features.Catalog;
using Xunit;

namespace KillerSetup.Tests;

/// <summary>GitHub's side is a recorded answer, shortened to the fields that matter. No test goes online.</summary>
public class GitHubReleasesTests
{
    private static readonly KillerApp Pdf = new("KillerPDF", "KillerPDF.exe", "pdf");
    private static readonly string Recorded = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Recorded", "KillerPDF-latest.json"));

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };

    private static HttpResponseMessage Redirect(string to)
    {
        var answer = new HttpResponseMessage(HttpStatusCode.Found);
        answer.Headers.Location = new Uri(to);
        return answer;
    }

    [Fact]
    public async Task The_latest_release_is_read_from_GitHub_without_a_token_or_anything_personal()
    {
        var gitHub = new FakeGitHub(_ => Json(Recorded));

        var answer = await new GitHubReleases(gitHub).LatestAsync(Pdf);

        Assert.Equal(new Version(2, 0, 1), answer.Version);
        Assert.Equal("v2.0.1", answer.Tag);
        Assert.Null(answer.Failure);
        var asked = Assert.Single(gitHub.Asked);
        Assert.Equal("https://api.github.com/repos/SteveTheKiller/KillerPDF/releases/latest", asked.RequestUri!.ToString());
        Assert.Equal("KillerSetup", asked.Headers.UserAgent.ToString());
        Assert.Null(asked.Headers.Authorization);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData((HttpStatusCode)429)]
    public async Task Over_the_hourly_limit_the_release_page_still_names_the_version(HttpStatusCode refusal)
    {
        var gitHub = new FakeGitHub(asked => asked.RequestUri!.Host == "api.github.com"
            ? new HttpResponseMessage(refusal)
            : Redirect("https://github.com/SteveTheKiller/KillerPDF/releases/tag/v2.0.1"));

        var answer = await new GitHubReleases(gitHub).LatestAsync(Pdf);

        Assert.Equal(new Version(2, 0, 1), answer.Version);
        Assert.Equal("https://github.com/SteveTheKiller/KillerPDF/releases/latest", gitHub.Asked[1].RequestUri!.ToString());
    }

    [Fact]
    public async Task Refused_at_both_doors_is_a_refusal()
    {
        var gitHub = new FakeGitHub(_ => new HttpResponseMessage((HttpStatusCode)429));

        Assert.Equal(CheckFailure.Refused, (await new GitHubReleases(gitHub).LatestAsync(Pdf)).Failure);
    }

    [Fact]
    public async Task No_connection_and_a_check_that_hangs_are_both_offline()
    {
        var unplugged = new FakeGitHub(_ => throw new HttpRequestException("", new WebException("", WebExceptionStatus.NameResolutionFailure)));
        var hanging = new FakeGitHub(_ => throw new TaskCanceledException());

        Assert.Equal(CheckFailure.Offline, (await new GitHubReleases(unplugged).LatestAsync(Pdf)).Failure);
        Assert.Equal(CheckFailure.Offline, (await new GitHubReleases(hanging).LatestAsync(Pdf)).Failure);
    }

    [Fact]
    public async Task Closing_the_window_stops_the_check_instead_of_reporting_a_failure()
    {
        using var closed = new CancellationTokenSource();
        closed.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new GitHubReleases(new FakeGitHub(_ => Json(Recorded))).LatestAsync(Pdf, closed.Token));
    }

    [Theory]
    [InlineData("<html>Sign in to this network</html>")]
    [InlineData("[]")]
    [InlineData("""{"tag_name":"nightly","draft":false,"prerelease":false,"assets":[{"name":"KillerPDF.exe"}]}""")]
    [InlineData("""{"tag_name":"v3.0.0","draft":false,"prerelease":true,"assets":[{"name":"KillerPDF.exe"}]}""")]
    [InlineData("""{"tag_name":"v3.0.0","draft":false,"prerelease":false,"assets":[{"name":"KillerPDF-Portable.exe"}]}""")]
    public async Task An_answer_without_a_finished_release_and_its_installer_offers_nothing(string body)
    {
        var answer = await new GitHubReleases(new FakeGitHub(_ => Json(body))).LatestAsync(Pdf);

        Assert.Null(answer.Version);
        Assert.Equal(CheckFailure.Unreadable, answer.Failure);
    }
}

internal sealed class FakeGitHub(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
{
    public List<HttpRequestMessage> Asked { get; } = [];

    /// <summary>The answer comes once this is over.</summary>
    public Task Wait { get; init; } = Task.CompletedTask;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (Asked) Asked.Add(request);
        await Wait;
        return answer(request);
    }
}
