using System.ComponentModel;
using BuildBuddy.Agents.Developer.Models;
using Microsoft.SemanticKernel;

namespace BuildBuddy.Agents.Developer.Tools;

public sealed class IssuePollerTool
{
    private readonly IGitHubClient _gitHubClient;
    private readonly Func<string, Task<bool>> _isProcessed;
    private readonly string _agentLabel;

    public IssuePollerTool(IGitHubClient gitHubClient, Func<string, Task<bool>> isProcessed, string agentLabel = "agent-eligible")
    {
        _gitHubClient = gitHubClient;
        _isProcessed = isProcessed;
        _agentLabel = agentLabel;
    }

    [KernelFunction("poll_issues")]
    [Description("Polls GitHub for issues labelled with the agent label that have not yet been claimed. Returns unprocessed eligible issues.")]
    public async Task<IReadOnlyList<GitHubIssue>> PollIssuesAsync(CancellationToken cancellationToken)
    {
        try
        {
            var issues = await _gitHubClient.GetIssuesByLabelAsync(_agentLabel, cancellationToken);
            var unclaimed = new List<GitHubIssue>();

            foreach (var issue in issues)
            {
                var issueKey = $"issue-{issue.Number}";
                if (!await _isProcessed(issueKey))
                    unclaimed.Add(issue);
            }

            return unclaimed;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return [];
        }
    }
}
