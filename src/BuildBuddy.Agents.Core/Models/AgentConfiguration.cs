namespace BuildBuddy.Agents.Core.Models;

public sealed class AgentWorkerOptions
{
    public string AgentId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string AgentMdPath { get; set; } = string.Empty;
    public string SkillsPath { get; set; } = string.Empty;
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(60);
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(30);
    public TimeSpan HeartbeatInterval { get; set; } = TimeSpan.FromSeconds(60);
    public int MissedHeartbeatThreshold { get; set; } = 3;
    public double ConfidenceThreshold { get; set; } = 0.80;
    public string FeedbackLabelPattern { get; set; } = @"^\[Feedback\]";
    public string AgentLabel { get; set; } = "agent-eligible";
    public bool ExternalSkillSyncEnabled { get; set; } = false;
    public string? ExternalSkillRepoUrl { get; set; }
    public string ExternalSkillBranch { get; set; } = "main";
    public TimeSpan ExternalSkillSyncInterval { get; set; } = TimeSpan.FromMinutes(30);
}
