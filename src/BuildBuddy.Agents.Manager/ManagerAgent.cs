using BuildBuddy.Agents.Core.Skills;
using BuildBuddy.Agents.Manager.Tools;
using Microsoft.Extensions.Logging;

namespace BuildBuddy.Agents.Manager;

/// <summary>
/// Orchestrates the Manager Agent's email processing cycle.
/// Tools are invoked directly for reliability and testability — the system prompt from AGENT.md
/// is used for LLM calls within individual tools.
/// </summary>
public sealed class ManagerAgent
{
    private readonly SkillRegistry _skillRegistry;
    private readonly EmailPollerTool _emailPoller;
    private readonly EmailConfidenceScorerTool _confidenceScorer;
    private readonly EmailResponderTool _emailResponder;
    private readonly EmailFlagTool _emailFlag;
    private readonly ILogger<ManagerAgent> _logger;

    public ManagerAgent(
        SkillRegistry skillRegistry,
        EmailPollerTool emailPoller,
        EmailConfidenceScorerTool confidenceScorer,
        EmailResponderTool emailResponder,
        EmailFlagTool emailFlag,
        ILogger<ManagerAgent> logger)
    {
        _skillRegistry = skillRegistry;
        _emailPoller = emailPoller;
        _confidenceScorer = confidenceScorer;
        _emailResponder = emailResponder;
        _emailFlag = emailFlag;
        _logger = logger;
    }

    public async Task RunEmailCycleAsync(CancellationToken cancellationToken)
    {
        var emails = await _emailPoller.PollInboxAsync(cancellationToken);
        if (emails.Count == 0)
        {
            _logger.LogDebug("Manager email cycle: inbox empty.");
            return;
        }

        _logger.LogInformation("Manager email cycle: processing {Count} unread emails.", emails.Count);

        foreach (var email in emails)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            try
            {
                var confidence = await _confidenceScorer.ScoreAsync(email, cancellationToken);
                _logger.LogInformation(
                    "Email scored. MessageId={MessageId} Score={Score:F2} Category={Category} MeetsThreshold={MeetsThreshold}",
                    email.MessageId, confidence.Score, confidence.Category, confidence.MeetsThreshold);

                if (confidence.MeetsThreshold)
                {
                    var replyBody = $"Thank you for your email regarding '{email.Subject}'. We will follow up with you shortly.";
                    await _emailResponder.RespondAsync(email, replyBody, cancellationToken);
                }
                else
                {
                    await _emailFlag.FlagForReviewAsync(email, cancellationToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex,
                    "Error processing email. MessageId={MessageId}", email.MessageId);
            }
        }
    }
}
