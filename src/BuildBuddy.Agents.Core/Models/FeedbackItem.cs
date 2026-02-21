namespace BuildBuddy.Agents.Core.Models;

public enum FeedbackCategory
{
    BugReport,
    FeatureRequest,
    Praise,
    Complaint,
    Question,
    Other
}

public enum UrgencyLevel
{
    Low,
    Medium,
    High,
    Critical
}

public sealed class FeedbackItem
{
    public Guid FeedbackId { get; init; } = Guid.NewGuid();
    public required string SourceMessageId { get; init; }
    public required FeedbackCategory Category { get; init; }
    public required double SentimentScore { get; init; }
    public required UrgencyLevel UrgencyLevel { get; init; }
    public required string KeyTheme { get; init; }
    public required DateTimeOffset ReceivedAt { get; init; }
    public required DateTimeOffset CategorizedAt { get; init; }
    public required bool IsHighPriority { get; init; }
    public bool HumanReviewRequested { get; init; }
}
