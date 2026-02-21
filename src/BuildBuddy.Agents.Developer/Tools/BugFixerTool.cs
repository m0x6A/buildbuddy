using System.ComponentModel;
using BuildBuddy.Agents.Developer.Models;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;

namespace BuildBuddy.Agents.Developer.Tools;

public sealed class BugFixerTool
{
    private readonly ICopilotImplementer _copilot;
    private readonly IGitHubClient _gitHubClient;
    private readonly ILogger<BugFixerTool> _logger;

    public BugFixerTool(
        ICopilotImplementer copilot,
        IGitHubClient gitHubClient,
        ILogger<BugFixerTool> logger)
    {
        _copilot = copilot;
        _gitHubClient = gitHubClient;
        _logger = logger;
    }

    [KernelFunction("fix_bug")]
    [Description("Analyses a bug issue and produces a targeted fix on a new branch. Posts a comment with findings if the bug cannot be resolved autonomously.")]
    public async Task<ImplementationResult> FixAsync(GitHubIssue issue, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _copilot.ImplementBugFixAsync(issue, cancellationToken);

            if (!result.Success)
            {
                _logger.LogWarning(
                    "Bug fix insufficient for issue #{Number}: {Reason}",
                    issue.Number, result.FailureReason);

                var comment = $"""
                    ## Bug Analysis

                    I investigated this bug and was unable to produce an autonomous fix.

                    **Root cause findings**: {result.FailureReason ?? "Could not determine root cause with available context."}

                    **Recommended action**: Manual review required.

                    ---
                    *Analysed by BuildBuddy Developer Agent.*
                    """;

                await _gitHubClient.PostCommentAsync(issue.RepositoryFullName, issue.Number, comment, cancellationToken);
            }

            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Bug fix failed for issue #{Number}", issue.Number);
            return new ImplementationResult { Success = false, FailureReason = ex.Message };
        }
    }
}
