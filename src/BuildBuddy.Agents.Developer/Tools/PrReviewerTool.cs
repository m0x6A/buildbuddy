using System.ComponentModel;
using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Developer.Models;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;

namespace BuildBuddy.Agents.Developer.Tools;

public sealed class PrReviewerTool
{
    private readonly ICopilotImplementer _copilot;
    private readonly IGitHubClient _gitHubClient;
    private readonly Func<string, CancellationToken, Task<bool>> _isProcessed;
    private readonly Func<string, MessageDisposition, CancellationToken, Task> _markProcessed;
    private readonly ILogger<PrReviewerTool> _logger;

    public PrReviewerTool(
        ICopilotImplementer copilot,
        IGitHubClient gitHubClient,
        Func<string, CancellationToken, Task<bool>> isProcessed,
        Func<string, MessageDisposition, CancellationToken, Task> markProcessed,
        ILogger<PrReviewerTool> logger)
    {
        _copilot = copilot;
        _gitHubClient = gitHubClient;
        _isProcessed = isProcessed;
        _markProcessed = markProcessed;
        _logger = logger;
    }

    [KernelFunction("review_pull_request")]
    [Description("Reviews a GitHub PR labelled for agent review. Posts acknowledgement, then structured review with code quality assessment.")]
    public async Task ReviewAsync(
        int prNumber,
        string repositoryFullName,
        CancellationToken cancellationToken)
    {
        var prKey = $"pr-{prNumber}";
        if (await _isProcessed(prKey, cancellationToken))
        {
            _logger.LogDebug("PR #{PrNumber} already reviewed — skipping.", prNumber);
            return;
        }

        try
        {
            // 1. Post acknowledgement immediately
            await _gitHubClient.PostCommentAsync(
                repositoryFullName, prNumber,
                "👋 BuildBuddy Developer Agent is reviewing this PR. Results will be posted shortly.",
                cancellationToken);

            // 2. Perform review
            var reviewBody = await _copilot.ReviewPullRequestAsync(prNumber, repositoryFullName, cancellationToken);

            // 3. Post structured review
            await _gitHubClient.PostCommentAsync(repositoryFullName, prNumber, reviewBody, cancellationToken);

            await _markProcessed(prKey, MessageDisposition.Responded, cancellationToken);

            _logger.LogInformation("PR #{PrNumber} reviewed in {Repo}.", prNumber, repositoryFullName);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "PR review failed for #{PrNumber}", prNumber);
        }
    }
}
