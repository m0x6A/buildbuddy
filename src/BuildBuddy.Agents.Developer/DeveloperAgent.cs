using BuildBuddy.Agents.Core.Skills;
using BuildBuddy.Agents.Developer.Models;
using BuildBuddy.Agents.Developer.Tools;
using Microsoft.Extensions.Logging;

namespace BuildBuddy.Agents.Developer;

public sealed class DeveloperAgent
{
    private readonly SkillRegistry _skillRegistry;
    private readonly IssuePollerTool _issuePoller;
    private readonly IssueClaimerTool _issueClaimer;
    private readonly FeatureDeveloperTool _featureDeveloper;
    private readonly PullRequestTool _pullRequestTool;
    private readonly BugFixerTool? _bugFixer;
    private readonly PrReviewerTool? _prReviewer;
    private readonly ILogger<DeveloperAgent> _logger;

    public DeveloperAgent(
        SkillRegistry skillRegistry,
        IssuePollerTool issuePoller,
        IssueClaimerTool issueClaimer,
        FeatureDeveloperTool featureDeveloper,
        PullRequestTool pullRequestTool,
        ILogger<DeveloperAgent> logger,
        BugFixerTool? bugFixer = null,
        PrReviewerTool? prReviewer = null)
    {
        _skillRegistry = skillRegistry;
        _issuePoller = issuePoller;
        _issueClaimer = issueClaimer;
        _featureDeveloper = featureDeveloper;
        _pullRequestTool = pullRequestTool;
        _logger = logger;
        _bugFixer = bugFixer;
        _prReviewer = prReviewer;
    }

    public async Task RunIssueCycleAsync(CancellationToken cancellationToken)
    {
        var issues = await _issuePoller.PollIssuesAsync(cancellationToken);
        if (issues.Count == 0)
        {
            _logger.LogDebug("Developer issue cycle: no eligible issues.");
            return;
        }

        _logger.LogInformation("Developer issue cycle: {Count} eligible issues found.", issues.Count);

        foreach (var issue in issues)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            try
            {
                var claimed = await _issueClaimer.ClaimAsync(issue, cancellationToken);
                if (!claimed)
                    continue;

                var isBug = issue.Labels.Contains("bug");

                ImplementationResult result;
                if (isBug && _bugFixer is not null)
                    result = await _bugFixer.FixAsync(issue, cancellationToken);
                else
                    result = await _featureDeveloper.ImplementAsync(issue, cancellationToken);

                if (result.Success)
                    await _pullRequestTool.OpenDraftPrAsync(issue, result, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error processing issue #{Number}", issue.Number);
            }
        }
    }
}
