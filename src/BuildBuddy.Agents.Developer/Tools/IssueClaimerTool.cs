using System.ComponentModel;
using BuildBuddy.Agents.Core;
using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Developer.Models;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;

namespace BuildBuddy.Agents.Developer.Tools;

public sealed class IssueClaimerTool
{
    private readonly IGitHubClient _gitHubClient;
    private readonly Func<string, MessageDisposition, CancellationToken, Task> _markProcessed;
    private readonly ILogger<IssueClaimerTool> _logger;

    public IssueClaimerTool(
        IGitHubClient gitHubClient,
        Func<string, MessageDisposition, CancellationToken, Task> markProcessed,
        ILogger<IssueClaimerTool> logger)
    {
        _gitHubClient = gitHubClient;
        _markProcessed = markProcessed;
        _logger = logger;
    }

    [KernelFunction("claim_issue")]
    [Description("Claims a GitHub issue by adding the 'agent-in-progress' label and recording it in the processed log.")]
    public async Task<bool> ClaimAsync(GitHubIssue issue, CancellationToken cancellationToken)
    {
        try
        {
            await _gitHubClient.AddLabelAsync(issue.RepositoryFullName, issue.Number, "agent-in-progress", cancellationToken);
            await _markProcessed($"issue-{issue.Number}", MessageDisposition.Claimed, cancellationToken);

            AgentTelemetry.IssueClaimed.Add(1,
                new KeyValuePair<string, object?>("repo", issue.RepositoryFullName));

            _logger.LogInformation(
                "Issue claimed. Repo={Repo} IssueNumber={Number} Title={Title}",
                issue.RepositoryFullName, issue.Number, issue.Title);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to claim issue #{Number}", issue.Number);
            return false;
        }
    }
}
