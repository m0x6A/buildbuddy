using System.ComponentModel;
using BuildBuddy.Agents.Developer.Models;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;

namespace BuildBuddy.Agents.Developer.Tools;

public sealed class FeatureDeveloperTool
{
    private readonly ICopilotImplementer _copilot;
    private readonly IGitHubClient _gitHubClient;
    private readonly ILogger<FeatureDeveloperTool> _logger;

    public FeatureDeveloperTool(
        ICopilotImplementer copilot,
        IGitHubClient gitHubClient,
        ILogger<FeatureDeveloperTool> logger)
    {
        _copilot = copilot;
        _gitHubClient = gitHubClient;
        _logger = logger;
    }

    [KernelFunction("implement_feature")]
    [Description("Implements a feature from a GitHub issue using the Copilot SDK. Returns branch name on success, null if insufficient detail.")]
    public async Task<ImplementationResult> ImplementAsync(GitHubIssue issue, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _copilot.ImplementFeatureAsync(issue, cancellationToken);

            if (!result.Success)
            {
                _logger.LogWarning(
                    "Feature implementation insufficient for issue #{Number}: {Reason}",
                    issue.Number, result.FailureReason);

                var comment = $"I was unable to implement this feature autonomously.\n\n" +
                              $"**Reason**: {result.FailureReason}\n\n" +
                              "Please provide more specific requirements so I can proceed.";

                await _gitHubClient.PostCommentAsync(issue.RepositoryFullName, issue.Number, comment, cancellationToken);
            }

            return result;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Feature implementation failed for issue #{Number}", issue.Number);
            return new ImplementationResult { Success = false, FailureReason = ex.Message };
        }
    }
}
