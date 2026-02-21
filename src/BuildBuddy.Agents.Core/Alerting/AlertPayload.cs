namespace BuildBuddy.Agents.Core.Alerting;

public enum AlertType
{
    MissedHeartbeat,
    AgentError,
    CredentialExpired,
    SkillSyncFailed,
    HumanReviewRequired
}

public enum AlertSeverity
{
    Low,
    Medium,
    High,
    Critical
}

public enum AlertDestinationType
{
    Webhook,
    Email
}

public sealed class AlertDetails
{
    public int MissedHeartbeatCount { get; init; }
    public DateTimeOffset LastHeartbeat { get; init; }
    public TimeSpan HeartbeatInterval { get; init; }
    public int TaskQueueDepthAtLastHeartbeat { get; init; }
    public string? ErrorMessage { get; init; }
}

public sealed class AlertPayload
{
    public Guid AlertId { get; init; } = Guid.NewGuid();
    public required AlertType AlertType { get; init; }
    public required AlertSeverity Severity { get; init; }
    public required string AgentId { get; init; }
    public required string AgentDisplayName { get; init; }
    public required DateTimeOffset TriggeredAt { get; init; }
    public required AlertDetails Details { get; init; }
    public required string SuggestedAction { get; init; }
}

public sealed class AlertDestination
{
    public AlertDestinationType Type { get; init; }
    public required string Endpoint { get; init; }
}
