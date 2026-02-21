using System.ComponentModel;
using BuildBuddy.Agents.Core;
using BuildBuddy.Agents.Manager.Models;
using Microsoft.SemanticKernel;

namespace BuildBuddy.Agents.Manager.Tools;

public sealed class EmailConfidenceScorerTool
{
    private readonly IEmailConfidenceLlm _llm;
    private readonly double _confidenceThreshold;

    public EmailConfidenceScorerTool(IEmailConfidenceLlm llm, double confidenceThreshold = 0.80)
    {
        _llm = llm;
        _confidenceThreshold = confidenceThreshold;
    }

    [KernelFunction("score_email_confidence")]
    [Description("Scores the confidence that an email can be autonomously handled. Uses subject and sender only — email body is NEVER passed to the LLM.")]
    public async Task<ConfidenceResult> ScoreAsync(EmailSummary email, CancellationToken cancellationToken)
    {
        // IMPORTANT: only subject + sender are passed — never the email body (FR-007)
        var result = await _llm.ScoreAsync(email.Subject, email.Sender, cancellationToken);
        result.MeetsThreshold = result.Score >= _confidenceThreshold;

        AgentTelemetry.EmailConfidenceScore.Record(result.Score,
            new KeyValuePair<string, object?>("email.category", result.Category));

        return result;
    }
}
