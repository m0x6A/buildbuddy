using BuildBuddy.Agents.Core.Processing;
using BuildBuddy.Agents.Developer.Models;
using BuildBuddy.Agents.Developer.Tools;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Reqnroll;

namespace BuildBuddy.Agents.Developer.Tests.BDD.StepDefinitions;

[Binding]
public class BugResolutionSteps : IDisposable
{
    private readonly ScenarioContext _ctx;
    private readonly string _tempDir;
    private IGitHubClient? _gitHubClient;
    private ICopilotImplementer? _copilot;
    private ProcessedMessageLog? _processedLog;
    private DeveloperAgent? _developerAgent;
    private GitHubIssue? _bugIssue;
    private readonly List<string> _addedLabels = [];
    private readonly List<string> _postedComments = [];
    private readonly List<(string Title, string Body)> _openedPrs = [];

    public BugResolutionSteps(ScenarioContext ctx)
    {
        _ctx = ctx;
        _tempDir = Path.Combine(Path.GetTempPath(), $"bdd-bugs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    private async Task SetupAsync(bool bugFixSucceeds = true)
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
                    Number = 100,
                    Title = call.ArgAt<string>(1),
                    Body = call.ArgAt<string>(2),
                    BranchName = call.ArgAt<string>(3),
                    Url = "https://github.com/org/repo/pull/100",
                    IsDraft = true
                };
                _openedPrs.Add((pr.Title, pr.Body));
                return Task.FromResult(pr);
            });

        _copilot = Substitute.For<ICopilotImplementer>();
        _copilot.ImplementBugFixAsync(Arg.Any<GitHubIssue>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ImplementationResult
            {
                Success = bugFixSucceeds,
                BranchName = bugFixSucceeds ? "fix/login-button-mobile" : null,
                Summary = bugFixSucceeds ? "Root cause: missing touch event handler. Fixed by adding touchend listener." : null,
                FailureReason = bugFixSucceeds ? null : "Could not isolate root cause — intermittent failure requires production log analysis."
            }));

        var issuePoller = new IssuePollerTool(_gitHubClient, _processedLog, "agent-eligible");
        var issueClaimer = new IssueClaimerTool(_gitHubClient, _processedLog, NullLogger<IssueClaimerTool>.Instance);
        var featureDeveloper = new FeatureDeveloperTool(_copilot, _gitHubClient, NullLogger<FeatureDeveloperTool>.Instance);
        var pullRequestTool = new PullRequestTool(_gitHubClient, NullLogger<PullRequestTool>.Instance);
        var bugFixer = new BugFixerTool(_copilot, _gitHubClient, NullLogger<BugFixerTool>.Instance);

        _developerAgent = new DeveloperAgent(
            new BuildBuddy.Agents.Core.Skills.SkillRegistry(new BuildBuddy.Agents.Core.Skills.SkillLoader()),
            issuePoller, issueClaimer, featureDeveloper, pullRequestTool,
            NullLogger<DeveloperAgent>.Instance,
            bugFixer: bugFixer);
    }

    [Given(@"a bug issue labelled ""(.+)"" and ""(.+)"" with title ""(.+)"" exists")]
    public async Task GivenBugIssueExists(string label1, string label2, string title)
    {
        await SetupAsync(bugFixSucceeds: !title.Contains("Intermittent"));

        _bugIssue = new GitHubIssue
        {
            Number = 55,
            Title = title,
            Description = "Steps to reproduce: tap login button on iOS Safari. Button does not respond.",
            RepositoryFullName = "org/repo",
            Labels = new[] { label1, label2 },
            Url = "https://github.com/org/repo/issues/55",
            CreatedAt = DateTimeOffset.UtcNow
        };

        _gitHubClient!.GetIssuesByLabelAsync("agent-eligible", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<GitHubIssue>>(new[] { _bugIssue }));
    }

    [Given("the bug is too complex for autonomous resolution")]
    public void GivenBugTooComplex()
    {
        _copilot!.ImplementBugFixAsync(Arg.Any<GitHubIssue>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ImplementationResult
            {
                Success = false,
                FailureReason = "Could not isolate root cause — intermittent failure requires production log analysis."
            }));
    }

    [When("the Developer Agent runs its bug-fix cycle")]
    public async Task WhenDeveloperAgentRunsBugFixCycle()
    {
        await _developerAgent!.RunIssueCycleAsync(CancellationToken.None);
    }

    [When("the Developer Agent attempts to fix the bug")]
    public async Task WhenDeveloperAgentAttemptsFix()
    {
        await _developerAgent!.RunIssueCycleAsync(CancellationToken.None);
    }

    [Then(@"the bug is claimed with the ""(.+)"" label")]
    public void ThenBugIsClaimedWithLabel(string label)
    {
        _addedLabels.Should().Contain(label);
    }

    [Then("a draft PR is opened with a root cause description in the body")]
    public void ThenDraftPrOpenedWithRootCause()
    {
        _openedPrs.Should().HaveCountGreaterThanOrEqualTo(1);
        _openedPrs.Should().Contain(pr =>
            pr.Body.Contains("Root cause") || pr.Body.Contains("Fixed by") || pr.Body.Contains("fix"));
    }

    [Then("no bug-fix PR is opened")]
    public void ThenNoBugFixPrOpened()
    {
        _openedPrs.Should().BeEmpty();
    }

    [Then("a comment is posted with bug analysis findings")]
    public void ThenCommentPostedWithFindings()
    {
        _postedComments.Should().HaveCountGreaterThanOrEqualTo(1);
        _postedComments.Should().Contain(c => c.Contains("Root cause") || c.Contains("analysis") || c.Contains("fix"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
