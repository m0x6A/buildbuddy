using System.ComponentModel;
using BuildBuddy.Agents.Core;
using BuildBuddy.Agents.Developer.Models;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;

namespace BuildBuddy.Agents.Developer.Tools;

public sealed class PullRequestTool
{
    private readonly IGitHubClient _gitHubClient;
    private readonly ILogger<PullRequestTool> _logger;

    public PullRequestTool(IGitHubClient gitHubClient, ILogger<PullRequestTool> logger)
    {
        _gitHubClient = gitHubClient;
        _logger = logger;
    }

    [KernelFunction("open_pull_request")]
    [Description("Opens a draft pull request for a completed feature or bug fix. The PR body includes Closes #<issue> and a change summary.")]
    public async Task<PullRequest?> OpenDraftPrAsync(
        GitHubIssue issue,
        ImplementationResult implementation,
        CancellationToken cancellationToken)
    {
        if (!implementation.Success || string.IsNullOrEmpty(implementation.BranchName))
        {
            _logger.LogWarning("Cannot open PR for issue #{Number} — implementation was not successful.", issue.Number);
            return null;
        }

        try
        {
            var prBody = $"""
                ## Summary

                Closes #{issue.Number}

                {implementation.Summary ?? "Automated feature implementation by BuildBuddy Developer Agent."}

                ---
                *This PR was opened autonomously by the BuildBuddy Developer Agent.*
                """;

            var pr = await _gitHubClient.CreateDraftPullRequestAsync(
                issue.RepositoryFullName,
                $"feat: {issue.Title}",
                prBody,
                implementation.BranchName,
                cancellationToken);

            AgentTelemetry.PrOpened.Add(1,
                new KeyValuePair<string, object?>("repo", issue.RepositoryFullName));

            _logger.LogInformation(
                "Draft PR opened. Repo={Repo} PR={PrNumber} Issue={IssueNumber} Branch={Branch}",
                issue.RepositoryFullName, pr.Number, issue.Number, implementation.BranchName);

            return pr;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex,
                "Failed to open draft PR for issue #{Number}", issue.Number);
            return null;
        }
    }
}
