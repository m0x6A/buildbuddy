using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Developer.Models;
using BuildBuddy.Agents.Developer.Tools;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Reqnroll;

namespace BuildBuddy.Agents.Developer.Tests.BDD.StepDefinitions;

[Binding]
public class PrReviewSteps
{
    private readonly ScenarioContext _ctx;
    private readonly Dictionary<string, MessageDisposition> _processedMessages = [];
    private IGitHubClient? _gitHubClient;
    private ICopilotImplementer? _copilot;
    private PrReviewerTool? _prReviewer;
    private readonly List<string> _postedComments = [];

    private Func<string, CancellationToken, Task<bool>> IsProcessed =>
        (id, _) => Task.FromResult(_processedMessages.ContainsKey(id));

    private Func<string, MessageDisposition, CancellationToken, Task> MarkProcessed =>
        (id, d, _) => { _processedMessages[id] = d; return Task.CompletedTask; };

    public PrReviewSteps(ScenarioContext ctx)
    {
        _ctx = ctx;
    }

    private Task SetupAsync(string reviewBody = "## Code Review\n\n✅ No issues found. LGTM!")
    {
        _gitHubClient = Substitute.For<IGitHubClient>();
        _gitHubClient
            .When(x => x.PostCommentAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>()))
            .Do(call => _postedComments.Add(call.ArgAt<string>(2)));

        _copilot = Substitute.For<ICopilotImplementer>();
        _copilot.ReviewPullRequestAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(reviewBody));

        _prReviewer = new PrReviewerTool(_copilot, _gitHubClient, IsProcessed, MarkProcessed, NullLogger<PrReviewerTool>.Instance);

        return Task.CompletedTask;
    }

    [Given(@"a GitHub PR #(\d+) labelled ""agent-review"" exists in ""(.+)""")]
    public async Task GivenGitHubPrExists(int prNumber, string repo)
    {
        await SetupAsync();
        _ctx["prNumber"] = prNumber;
        _ctx["repo"] = repo;
    }

    [Given("the PR has no code quality issues")]
    public void GivenPrHasNoIssues()
    {
        _copilot!.ReviewPullRequestAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("## Code Review\n\n✅ LGTM! No issues found. Clean code, good test coverage."));
    }

    [When("the Developer Agent reviews the PR")]
    public async Task WhenDeveloperAgentReviewsPr()
    {
        var prNumber = (int)_ctx["prNumber"];
        var repo = (string)_ctx["repo"];
        await _prReviewer!.ReviewAsync(prNumber, repo, CancellationToken.None);
    }

    [Then(@"an acknowledgement comment is posted on PR #(\d+)")]
    public void ThenAcknowledgementPosted(int prNumber)
    {
        _postedComments.Should().HaveCountGreaterThanOrEqualTo(1);
        _postedComments[0].Should().Contain("reviewing");
    }

    [Then("a structured review comment is posted covering code quality")]
    public void ThenStructuredReviewPosted()
    {
        _postedComments.Should().HaveCountGreaterThanOrEqualTo(2);
        _postedComments.Should().Contain(c => c.Contains("Code Review") || c.Contains("quality") || c.Contains("LGTM"));
    }

    [Then("the review comment indicates approval or a clean assessment")]
    public void ThenReviewIndicatesApproval()
    {
        _postedComments.Should().Contain(c =>
            c.Contains("LGTM") || c.Contains("approve") || c.Contains("clean") || c.Contains("No issues"));
    }
}
