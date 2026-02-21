using BuildBuddy.Agents.Developer.Models;
using BuildBuddy.Agents.Developer.Tools;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace BuildBuddy.Agents.Developer.Tests.Unit.Tools;

public class IssuePollerToolTests
{
    private static Func<string, Task<bool>> BuildIsProcessed(params string[] processedIds)
    {
        var set = new HashSet<string>(processedIds);
        return id => Task.FromResult(set.Contains(id));
    }

    private static GitHubIssue BuildIssue(int number, string title = "Test issue", params string[] labels) =>
        new()
        {
            Number = number,
            Title = title,
            Description = "Test description with enough detail for implementation.",
            RepositoryFullName = "org/repo",
            Labels = labels.Length > 0 ? labels : new[] { "agent-eligible", "feature-request" },
            Url = $"https://github.com/org/repo/issues/{number}",
            CreatedAt = DateTimeOffset.UtcNow
        };

    [Fact]
    public async Task PollIssuesAsync_ReturnsOnlyIssuesWithAgentLabel()
    {
        var ghClient = Substitute.For<IGitHubClient>();
        ghClient.GetIssuesByLabelAsync("agent-eligible", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<GitHubIssue>>(new[]
            {
                BuildIssue(1, "Feature 1", "agent-eligible", "feature-request"),
                BuildIssue(2, "Feature 2", "agent-eligible", "bug")
            }));

        var tool = new IssuePollerTool(ghClient, BuildIsProcessed(), agentLabel: "agent-eligible");

        var result = await tool.PollIssuesAsync(CancellationToken.None);

        result.Should().HaveCount(2);
    }

    [Fact]
    public async Task PollIssuesAsync_SkipsAlreadyClaimedIssues()
    {
        var ghClient = Substitute.For<IGitHubClient>();
        ghClient.GetIssuesByLabelAsync("agent-eligible", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<GitHubIssue>>(new[]
            {
                BuildIssue(1, "Feature 1"),
                BuildIssue(2, "Feature 2")
            }));

        var tool = new IssuePollerTool(ghClient, BuildIsProcessed("issue-1"), agentLabel: "agent-eligible");

        var result = await tool.PollIssuesAsync(CancellationToken.None);

        result.Should().HaveCount(1);
        result[0].Number.Should().Be(2);
    }

    [Fact]
    public async Task PollIssuesAsync_EmptyRepo_ReturnsEmptyList()
    {
        var ghClient = Substitute.For<IGitHubClient>();
        ghClient.GetIssuesByLabelAsync("agent-eligible", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<GitHubIssue>>(Array.Empty<GitHubIssue>()));

        var tool = new IssuePollerTool(ghClient, BuildIsProcessed(), agentLabel: "agent-eligible");

        var result = await tool.PollIssuesAsync(CancellationToken.None);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task PollIssuesAsync_RateLimitError_ReturnsEmptyList()
    {
        var ghClient = Substitute.For<IGitHubClient>();
        ghClient.GetIssuesByLabelAsync("agent-eligible", Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("API rate limit exceeded"));

        var tool = new IssuePollerTool(ghClient, BuildIsProcessed(), agentLabel: "agent-eligible");

        var result = await tool.PollIssuesAsync(CancellationToken.None);

        result.Should().BeEmpty();
    }
}
