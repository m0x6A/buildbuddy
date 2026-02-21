using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace BuildBuddy.Agents.Core;

/// <summary>
/// Shared OpenTelemetry instrumentation for all BuildBuddy agents.
/// </summary>
public static class AgentTelemetry
{
    public const string SourceName = "BuildBuddy.Agents";
    public const string Version = "1.0.0";

    public static readonly ActivitySource ActivitySource = new(SourceName, Version);
    public static readonly Meter Meter = new(SourceName, Version);

    // Counters
    public static readonly Counter<long> HeartbeatEmitted =
        Meter.CreateCounter<long>("agent.heartbeat.emitted", description: "Number of heartbeats emitted by agents.");

    public static readonly Counter<long> IssueClaimed =
        Meter.CreateCounter<long>("agent.issue.claimed", description: "Number of GitHub issues claimed by the Developer Agent.");

    public static readonly Counter<long> PrOpened =
        Meter.CreateCounter<long>("agent.pr.opened", description: "Number of draft PRs opened by the Developer Agent.");

    public static readonly Counter<long> EmailProcessed =
        Meter.CreateCounter<long>("agent.email.processed", description: "Number of emails processed by the Manager Agent.");

    public static readonly Counter<long> SkillSynced =
        Meter.CreateCounter<long>("agent.skill.synced", description: "Number of skills synced from remote source.");

    public static readonly Counter<long> SkillReloaded =
        Meter.CreateCounter<long>("agent.skill.reloaded", description: "Number of skill registry reload operations.");

    public static readonly Counter<long> AlertSent =
        Meter.CreateCounter<long>("agent.alert.sent", description: "Number of alerts sent by the AlertService.");

    // Histograms
    public static readonly Histogram<double> EmailConfidenceScore =
        Meter.CreateHistogram<double>("agent.email.confidence_score",
            description: "Distribution of email confidence scores from the scorer tool.");
}
