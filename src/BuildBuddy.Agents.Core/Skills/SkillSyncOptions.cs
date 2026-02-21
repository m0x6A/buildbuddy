namespace BuildBuddy.Agents.Core.Skills;

public sealed class SkillSyncOptions
{
    public bool Enabled { get; set; }
    public TimeSpan SyncInterval { get; set; } = TimeSpan.FromMinutes(30);
    public string RemoteBaseUrl { get; set; } = "";
    public string[] Skills { get; set; } = [];
    public string LocalSkillsPath { get; set; } = "";
}
