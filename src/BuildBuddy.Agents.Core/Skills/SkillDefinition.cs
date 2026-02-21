namespace BuildBuddy.Agents.Core.Skills;

public sealed class SkillDefinition
{
    public required string SkillId { get; init; }
    public required string AgentId { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public IReadOnlyList<string> ToolNames { get; init; } = [];
    public IReadOnlyList<string> ScriptPaths { get; init; } = [];
    public required string InstructionBody { get; init; }
    public required DateTimeOffset LoadedAt { get; init; }
    public required string SourceFilePath { get; init; }
    public bool IsUserInvokable { get; init; } = true;
    public string? Version { get; init; }
}
