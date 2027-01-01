using System.Net;
using LANCommander.SDK.Updating;
using LANCommander.Server.Services;
using LANCommander.Server.Services.Abstractions;
using LANCommander.Server.Settings.Enums;
using LANCommander.Server.Tests.Mocks;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Octokit;
using Semver;
using Shouldly;

namespace LANCommander.Server.Tests.Services;

/// <summary>The fork must only ever update itself to its own releases.</summary>
public class GitHubServiceTests
{
    private static readonly SemVersion Current = SemVersion.Parse("2.2.2");

    // Strict, so asking for any other repository fails the test
    private readonly Mock<IGitHubClient> _client = new(MockBehavior.Strict);

    private GitHubService CreateSubject()
    {
        var version = new Mock<IVersionProvider>();
        version.Setup(v => v.GetCurrentVersion()).Returns(Current);

        return new GitHubService(NullLogger<GitHubService>.Instance, version.Object, _client.Object);
    }

    [Theory]
    [InlineData("2.2.3-lan.1", "2.2.3-lan.1")]
    [InlineData("99.0.0", "2.2.2")]
    [InlineData("99.0.0-rc.1", "2.2.2")]
    public async Task OnlyForkReleasesAreOffered(string latest, string expected)
    {
        _client.Setup(c => c.Repository.Release.GetLatest(ForkReleases.Owner, ForkReleases.Repository))
            .ReturnsAsync(GitHubServiceMockFactory.CreateRelease(SemVersion.Parse(latest)));

        (await CreateSubject().GetLatestVersionAsync(ReleaseChannel.Stable)).ToString().ShouldBe(expected);
    }

    [Fact]
    public async Task NoReleasesMeansNoUpdate()
    {
        _client.Setup(c => c.Repository.Release.GetLatest(ForkReleases.Owner, ForkReleases.Repository))
            .ThrowsAsync(new NotFoundException("Not Found", HttpStatusCode.NotFound));

        (await CreateSubject().GetLatestVersionAsync(ReleaseChannel.Stable)).ShouldBe(Current);
    }

    [Fact]
    public async Task OfficialReleasesAreNotListed()
    {
        _client.Setup(c => c.Repository.Release.GetAll(ForkReleases.Owner, ForkReleases.Repository, It.IsAny<ApiOptions>()))
            .ReturnsAsync([
                GitHubServiceMockFactory.CreateRelease(SemVersion.Parse("99.0.0")),
                GitHubServiceMockFactory.CreateRelease(SemVersion.Parse("2.2.3-lan.1")),
            ]);

        var releases = await CreateSubject().GetReleasesAsync(5);

        releases.Select(r => r.TagName.TrimStart('v')).ShouldBe(["2.2.3-lan.1"]);
    }

    [Fact]
    public void ForkVersionsSortBetweenUpstreamReleases()
    {
        SemVersion.Parse("2.2.3-lan.1").ComparePrecedenceTo(SemVersion.Parse("2.2.2")).ShouldBePositive();
        SemVersion.Parse("2.2.3-lan.2").ComparePrecedenceTo(SemVersion.Parse("2.2.3-lan.1")).ShouldBePositive();
        SemVersion.Parse("2.2.3-lan.2").ComparePrecedenceTo(SemVersion.Parse("2.2.3")).ShouldBeNegative();
    }
}
