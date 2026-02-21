using Orleans;

namespace BuildBuddy.Agents.Core.Skills;

[GenerateSerializer]
public sealed class SkillDefinition
{
    [Id(0)] public required string SkillId { get; init; }
    [Id(1)] public required string AgentId { get; init; }
    [Id(2)] public required string Name { get; init; }
    [Id(3)] public required string Description { get; init; }
    [Id(4)] public IReadOnlyList<string> ToolNames { get; init; } = [];
    [Id(5)] public IReadOnlyList<string> ScriptPaths { get; init; } = [];
    [Id(6)] public required string InstructionBody { get; init; }
    [Id(7)] public required DateTimeOffset LoadedAt { get; init; }
    [Id(8)] public required string SourceFilePath { get; init; }
    [Id(9)] public bool IsUserInvokable { get; init; } = true;
    [Id(10)] public string? Version { get; init; }
}
