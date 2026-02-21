using Orleans;

namespace BuildBuddy.Agents.Core.Grains;

[GenerateSerializer]
public sealed class SkillRegistryGrainState
{
    [Id(0)] public string AgentId { get; set; } = string.Empty;
    [Id(1)] public string SkillsPath { get; set; } = string.Empty;
}
