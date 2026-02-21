using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace BuildBuddy.Agents.Core.Skills;

public sealed class SkillLoader
{
    private static readonly IDeserializer _yaml = new DeserializerBuilder()
        .WithNamingConvention(HyphenatedNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();

    public async Task<SkillDefinition> LoadAsync(
        string agentId,
        string filePath,
        CancellationToken cancellationToken)
    {
        var content = await File.ReadAllTextAsync(filePath, cancellationToken);
        var (frontmatter, body) = ParseFrontmatter(content);

        if (string.IsNullOrWhiteSpace(frontmatter.GetValueOrDefault("name") as string))
            throw new ArgumentException($"SKILL.md at '{filePath}' is missing required 'name' field.", nameof(filePath));

        var name = (string)frontmatter["name"]!;
        var directoryName = Path.GetFileName(Path.GetDirectoryName(filePath)!);

        if (!string.Equals(name, directoryName, StringComparison.Ordinal))
            throw new ArgumentException(
                $"Skill 'name' field '{name}' does not match parent directory '{directoryName}'. They must match.",
                nameof(filePath));

        if (string.IsNullOrWhiteSpace(frontmatter.GetValueOrDefault("description") as string))
            throw new ArgumentException($"SKILL.md '{name}' is missing required 'description' field.", nameof(filePath));

        var toolNames = ParseStringList(frontmatter, "tools");
        var scriptPaths = ParseStringList(frontmatter, "scripts");
        var isUserInvokable = frontmatter.TryGetValue("user-invokable", out var ui) && ui is bool b ? b : true;

        return new SkillDefinition
        {
            SkillId = name,
            AgentId = agentId,
            Name = name,
            Description = (string)frontmatter["description"]!,
            ToolNames = toolNames,
            ScriptPaths = scriptPaths,
            InstructionBody = body.Trim(),
            LoadedAt = DateTimeOffset.UtcNow,
            SourceFilePath = filePath,
            IsUserInvokable = isUserInvokable,
            Version = frontmatter.TryGetValue("version", out var v) ? v as string : null
        };
    }

    private static (Dictionary<string, object?> frontmatter, string body) ParseFrontmatter(string content)
    {
        if (!content.TrimStart().StartsWith("---"))
            return ([], content);

        var lines = content.Split('\n');
        var start = -1;
        var end = -1;

        for (var i = 0; i < lines.Length; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed == "---")
            {
                if (start == -1)
                    start = i;
                else
                {
                    end = i;
                    break;
                }
            }
        }

        if (start == -1 || end == -1)
            return ([], content);

        var yamlBlock = string.Join('\n', lines[(start + 1)..end]);
        var body = string.Join('\n', lines[(end + 1)..]);

        var frontmatter = _yaml.Deserialize<Dictionary<string, object?>>(yamlBlock) ?? [];
        return (frontmatter, body);
    }

    private static IReadOnlyList<string> ParseStringList(Dictionary<string, object?> fm, string key)
    {
        if (!fm.TryGetValue(key, out var raw) || raw is null)
            return [];

        if (raw is List<object> list)
            return list.OfType<string>().ToList();

        return [];
    }
}
