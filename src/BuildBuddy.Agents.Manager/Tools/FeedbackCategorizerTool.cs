using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using BuildBuddy.Agents.Core.Alerting;
using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Manager.Models;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;

namespace BuildBuddy.Agents.Manager.Tools;

public sealed class FeedbackCategorizerTool
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IFeedbackClassifierLlm _llm;
    private readonly IAlertService _alertService;
    private readonly AlertDestination _alertDestination;
    private readonly string _feedbackLogPath;
    private readonly ILogger<FeedbackCategorizerTool> _logger;

    public FeedbackCategorizerTool(
        IFeedbackClassifierLlm llm,
        IAlertService alertService,
        AlertDestination alertDestination,
        string feedbackLogPath,
        ILogger<FeedbackCategorizerTool> logger)
    {
        _llm = llm;
        _alertService = alertService;
        _alertDestination = alertDestination;
        _feedbackLogPath = feedbackLogPath;
        _logger = logger;
    }

    [KernelFunction("categorize_feedback")]
    [Description("Categorizes a feedback email by category, sentiment, and urgency. Persists to feedback log. Raises alert if high priority.")]
    public async Task<FeedbackItem> CategorizeAsync(
        EmailSummary email,
        CancellationToken cancellationToken)
    {
        // Only subject + sender passed to LLM — no email body (FR-007)
        var classification = await _llm.ClassifyAsync(email.Subject, email.Sender, cancellationToken);

        var isHighPriority = classification.UrgencyLevel is UrgencyLevel.High or UrgencyLevel.Critical;

        var item = new FeedbackItem
        {
            SourceMessageId = email.MessageId,
            Category = classification.Category,
            SentimentScore = classification.SentimentScore,
            UrgencyLevel = classification.UrgencyLevel,
            KeyTheme = classification.KeyTheme,
            ReceivedAt = email.ReceivedAt,
            CategorizedAt = DateTimeOffset.UtcNow,
            IsHighPriority = isHighPriority
        };

        await PersistFeedbackItemAsync(item, cancellationToken);

        _logger.LogInformation(
            "Feedback categorized. MessageId={MessageId} Category={Category} Urgency={Urgency} IsHighPriority={IsHighPriority}",
            email.MessageId, item.Category, item.UrgencyLevel, item.IsHighPriority);

        if (isHighPriority)
        {
            var alert = new AlertPayload
            {
                AlertType = AlertType.HumanReviewRequired,
                Severity = AlertSeverity.High,
                AgentId = "manager",
                AgentDisplayName = "Manager Agent",
                TriggeredAt = DateTimeOffset.UtcNow,
                Details = new AlertDetails
                {
                    ErrorMessage = $"High-priority feedback received. Theme: {item.KeyTheme}"
                },
                SuggestedAction = $"Review urgent feedback from {email.Sender}."
            };
            await _alertService.SendAsync(alert, _alertDestination, cancellationToken);
        }

        return item;
    }

    private async Task PersistFeedbackItemAsync(FeedbackItem item, CancellationToken cancellationToken)
    {
        FeedbackLog log;
        if (File.Exists(_feedbackLogPath))
        {
            var existing = await File.ReadAllTextAsync(_feedbackLogPath, cancellationToken);
            log = JsonSerializer.Deserialize<FeedbackLog>(existing, JsonOptions) ?? new FeedbackLog();
        }
        else
        {
            log = new FeedbackLog();
        }

        log.Items.Add(item);
        log.LastUpdated = DateTimeOffset.UtcNow;

        var dir = Path.GetDirectoryName(_feedbackLogPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        await File.WriteAllTextAsync(_feedbackLogPath, JsonSerializer.Serialize(log, JsonOptions), cancellationToken);
    }
}
