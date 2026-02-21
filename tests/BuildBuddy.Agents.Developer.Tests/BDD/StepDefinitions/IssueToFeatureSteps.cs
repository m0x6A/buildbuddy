using BuildBuddy.Agents.Core.Processing;
using BuildBuddy.Agents.Developer.Models;
using BuildBuddy.Agents.Developer.Tools;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Reqnroll;

namespace BuildBuddy.Agents.Developer.Tests.BDD.StepDefinitions;

[Binding]
public class IssueToFeatureSteps : IDisposable
{
    private readonly ScenarioContext _ctx;
    private readonly string _tempDir;
    private IGitHubClient? _gitHubClient;
    private ICopilotImplementer? _copilot;
    private ProcessedMessageLog? _processedLog;
    private IssuePollerTool? _poller;
    private IssueClaimerTool? _claimer;
    private FeatureDeveloperTool? _featureDeveloper;
    private PullRequestTool? _pullRequestTool;
    private DeveloperAgent? _developerAgent;
    private GitHubIssue? _testIssue;
    private readonly List<string> _addedLabels = [];
    private readonly List<string> _postedComments = [];
    private readonly List<(string Title, string Body)> _openedPrs = [];

    public IssueToFeatureSteps(ScenarioContext ctx)
    {
        _ctx = ctx;
        _tempDir = Path.Combine(Path.GetTempPath(), $"bdd-issues-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    private async Task SetupAsync(bool featureSucceeds = true, string? failureReason = null)
    {
        _processedLog = new ProcessedMessageLog("developer", Path.Combine(_tempDir, "processed.json"));
        await _processedLog.LoadAsync(CancellationToken.None);

        _gitHubClient = Substitute.For<IGitHubClient>();
        _gitHubClient
            .When(x => x.AddLabelAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>()))
            .Do(call => _addedLabels.Add(call.ArgAt<string>(2)));
        _gitHubClient
            .When(x => x.PostCommentAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>()))
            .Do(call => _postedComments.Add(call.ArgAt<string>(2)));
        _gitHubClient.CreateDraftPullRequestAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var pr = new PullRequest
                {
                    Number = 99,
                    Title = call.ArgAt<string>(1),
                    Body = call.ArgAt<string>(2),
                    BranchName = call.ArgAt<string>(3),
                    Url = "https://github.com/org/repo/pull/99",
                    IsDraft = true
                };
                _openedPrs.Add((pr.Title, pr.Body));
                return Task.FromResult(pr);
            });

        _copilot = Substitute.For<ICopilotImplementer>();
        _copilot.ImplementFeatureAsync(Arg.Any<GitHubIssue>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ImplementationResult
            {
                Success = featureSucceeds,
                BranchName = featureSucceeds ? "feature/add-dark-mode-toggle" : null,
                Summary = featureSucceeds ? "Added dark mode toggle to settings page." : null,
                FailureReason = featureSucceeds ? null : (failureReason ?? "Issue description too vague for autonomous implementation.")
            }));

        _poller = new IssuePollerTool(_gitHubClient, _processedLog, "agent-eligible");
        _claimer = new IssueClaimerTool(_gitHubClient, _processedLog, NullLogger<IssueClaimerTool>.Instance);
        _featureDeveloper = new FeatureDeveloperTool(_copilot, _gitHubClient, NullLogger<FeatureDeveloperTool>.Instance);
        _pullRequestTool = new PullRequestTool(_gitHubClient, NullLogger<PullRequestTool>.Instance);
        _developerAgent = new DeveloperAgent(
            new BuildBuddy.Agents.Core.Skills.SkillRegistry(new BuildBuddy.Agents.Core.Skills.SkillLoader()),
            _poller, _claimer, _featureDeveloper, _pullRequestTool,
            NullLogger<DeveloperAgent>.Instance);
    }

    [Given(@"the Developer Agent is running with agent label ""(.+)""")]
    public async Task GivenDeveloperAgentRunning(string agentLabel)
    {
        await SetupAsync();
    }

    [Given(@"a GitHub issue labelled ""(.+)"" and ""(.+)"" exists with title ""(.+)""")]
    public void GivenGitHubIssueExists(string label1, string label2, string title)
    {
        _testIssue = new GitHubIssue
        {
            Number = 42,
            Title = title,
            Description = "Implement a toggle button in the settings page to switch between light and dark mode.",
            RepositoryFullName = "org/repo",
            Labels = new[] { label1, label2 },
            Url = "https://github.com/org/repo/issues/42",
            CreatedAt = DateTimeOffset.UtcNow
        };

        _gitHubClient!.GetIssuesByLabelAsync("agent-eligible", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<GitHubIssue>>(new[] { _testIssue }));
    }

    [Given(@"the issue description is too vague for autonomous implementation")]
    public void GivenIssueDescriptionTooVague()
    {
        _testIssue = new GitHubIssue
        {
            Number = _testIssue!.Number,
            Title = _testIssue.Title,
            Description = "Just make it better.",
            RepositoryFullName = _testIssue.RepositoryFullName,
            Labels = _testIssue.Labels,
            Url = _testIssue.Url,
            CreatedAt = _testIssue.CreatedAt
        };
        _gitHubClient!.GetIssuesByLabelAsync("agent-eligible", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<GitHubIssue>>(new[] { _testIssue }));

        // Override copilot to return failure
        _copilot!.ImplementFeatureAsync(Arg.Any<GitHubIssue>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ImplementationResult
            {
                Success = false,
                FailureReason = "Issue description too vague for autonomous implementation."
            }));
    }

    [When("the Developer Agent completes its poll cycle")]
    public async Task WhenDeveloperAgentCompletesPollCycle()
    {
        await _developerAgent!.RunIssueCycleAsync(CancellationToken.None);
    }

    [Then(@"the issue is claimed with the ""(.+)"" label added")]
    public void ThenIssueIsClaimed(string label)
    {
        _addedLabels.Should().Contain(label);
    }

    [Then(@"the issue ID is recorded in the processed message log with disposition ""(.+)""")]
    public async Task ThenIssueRecordedInLog(string disposition)
    {
        var isProcessed = await _processedLog!.IsProcessedAsync($"issue-{_testIssue!.Number}", CancellationToken.None);
        isProcessed.Should().BeTrue();
    }

    [Given(@"the Developer Agent has claimed issue #(\d+) ""(.+)""")]
    public async Task GivenDeveloperAgentHasClaimedIssue(int issueNumber, string title)
    {
        await SetupAsync();
        _testIssue = new GitHubIssue
        {
            Number = issueNumber,
            Title = title,
            Description = "Detailed implementation spec for dark mode.",
            RepositoryFullName = "org/repo",
            Labels = new[] { "agent-eligible", "feature-request", "agent-in-progress" },
            Url = $"https://github.com/org/repo/issues/{issueNumber}",
            CreatedAt = DateTimeOffset.UtcNow
        };

        _gitHubClient!.GetIssuesByLabelAsync("agent-eligible", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<GitHubIssue>>(new[] { _testIssue }));
    }

    [When("the Developer Agent implements the feature")]
    public async Task WhenDeveloperAgentImplementsFeature()
    {
        await _developerAgent!.RunIssueCycleAsync(CancellationToken.None);
    }

    [When("the Developer Agent attempts to implement the feature")]
    public async Task WhenDeveloperAgentAttemptsImplementation()
    {
        await _developerAgent!.RunIssueCycleAsync(CancellationToken.None);
    }

    [Then(@"a draft PR is opened referencing issue #(\d+)")]
    public void ThenDraftPrOpenedReferencingIssue(int issueNumber)
    {
        _openedPrs.Should().HaveCountGreaterThanOrEqualTo(1);
        _openedPrs.Should().Contain(pr => pr.Body.Contains($"#{issueNumber}"));
    }

    [Then(@"the PR body includes ""(.+)""")]
    public void ThenPrBodyIncludes(string text)
    {
        _openedPrs.Should().Contain(pr => pr.Body.Contains(text));
    }

    [Then("the PR body includes a summary of the changes made")]
    public void ThenPrBodyIncludesSummary()
    {
        _openedPrs.Should().HaveCountGreaterThanOrEqualTo(1);
        _openedPrs[0].Body.Should().NotBeNullOrWhiteSpace();
    }

    [Then("no PR is opened")]
    public void ThenNoPrOpened()
    {
        _openedPrs.Should().BeEmpty();
    }

    [Then("a comment is posted on the issue explaining the missing detail")]
    public void ThenCommentPostedOnIssue()
    {
        _postedComments.Should().HaveCountGreaterThanOrEqualTo(1);
        _postedComments.Should().Contain(c => c.Contains("unable to implement") || c.Contains("vague") || c.Contains("requirements"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
