using BuildBuddy.Agents.Core.Models;

namespace BuildBuddy.Agents.Manager.Models;

public sealed class FeedbackClassification
{
    public required FeedbackCategory Category { get; init; }
    public required double SentimentScore { get; init; }
    public required UrgencyLevel UrgencyLevel { get; init; }
    public required string KeyTheme { get; init; }
}

public interface IFeedbackClassifierLlm
{
    Task<FeedbackClassification> ClassifyAsync(
        string subject,
        string sender,
        CancellationToken cancellationToken);
}

public sealed class FeedbackLog
{
    public List<BuildBuddy.Agents.Core.Models.FeedbackItem> Items { get; set; } = [];
    public DateTimeOffset LastUpdated { get; set; }
}
