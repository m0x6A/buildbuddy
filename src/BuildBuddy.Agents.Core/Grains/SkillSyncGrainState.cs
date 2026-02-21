using Orleans;

namespace BuildBuddy.Agents.Core.Grains;

[GenerateSerializer]
public sealed class SkillSyncGrainState
{
    [Id(0)] public DateTimeOffset LastSyncAt { get; set; }
    [Id(1)] public int TotalSyncCount { get; set; }
}
