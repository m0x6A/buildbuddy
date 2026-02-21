namespace BuildBuddy.Agents.Manager.Models;

/// <summary>Metadata-only email summary — email body is never stored or passed to LLM (FR-007).</summary>
public sealed class EmailSummary
{
    public required string MessageId { get; init; }
    public required string Subject { get; init; }
    public required string Sender { get; init; }
    public required DateTimeOffset ReceivedAt { get; init; }
    public string? ThreadId { get; init; }
    public bool HasAttachments { get; init; }
}

public sealed class ConfidenceResult
{
    public required double Score { get; init; }
    public required string Category { get; init; }
    public bool MeetsThreshold { get; set; }
}

public interface IEmailGraphClient
{
    Task<IReadOnlyList<EmailSummary>> GetUnreadEmailsAsync(CancellationToken cancellationToken);
    Task SendReplyAsync(string messageId, string replyBody, CancellationToken cancellationToken);
}

public interface IEmailConfidenceLlm
{
    Task<ConfidenceResult> ScoreAsync(string subject, string sender, CancellationToken cancellationToken);
}
