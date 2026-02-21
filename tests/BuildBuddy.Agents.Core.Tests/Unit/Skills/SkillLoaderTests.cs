using BuildBuddy.Agents.Core.Skills;
using FluentAssertions;

namespace BuildBuddy.Agents.Core.Tests.Unit.Skills;

public class SkillLoaderTests : IDisposable
{
    private readonly string _tempDir;

    public SkillLoaderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"skill-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    private static string CreateSkillFile(string baseDir, string skillName, string content)
    {
        var skillDir = Path.Combine(baseDir, skillName);
        Directory.CreateDirectory(skillDir);
        var filePath = Path.Combine(skillDir, "SKILL.md");
        File.WriteAllText(filePath, content);
        return filePath;
    }

    [Fact]
    public async Task LoadAsync_ValidSkillMd_ReturnsSkillDefinition()
    {
        var md = """
            ---
            name: check-email
            description: Poll the inbox for new messages.
            version: 1.0.0
            ---
            # Check Email
            Instructions here.
            """;
        var filePath = CreateSkillFile(_tempDir, "check-email", md);

        var loader = new SkillLoader();
        var skill = await loader.LoadAsync("manager", filePath, CancellationToken.None);

        skill.Name.Should().Be("check-email");
        skill.Description.Should().Be("Poll the inbox for new messages.");
        skill.AgentId.Should().Be("manager");
        skill.Version.Should().Be("1.0.0");
        skill.InstructionBody.Should().Contain("# Check Email");
    }

    [Fact]
    public async Task LoadAsync_MissingName_ThrowsArgumentException()
    {
        var md = """
            ---
            description: No name here.
            ---
            Body.
            """;
        var filePath = CreateSkillFile(_tempDir, "no-name", md);
        var loader = new SkillLoader();

        var act = () => loader.LoadAsync("manager", filePath, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*name*");
    }

    [Fact]
    public async Task LoadAsync_NameMismatchesDirectory_ThrowsArgumentException()
    {
        var md = """
            ---
            name: wrong-name
            description: Name does not match directory.
            ---
            Body.
            """;
        var filePath = CreateSkillFile(_tempDir, "correct-name", md);
        var loader = new SkillLoader();

        var act = () => loader.LoadAsync("manager", filePath, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*match*");
    }

    [Fact]
    public async Task LoadAsync_WithToolsAndScripts_ParsesFrontmatterLists()
    {
        var md = """
            ---
            name: respond-to-client
            description: Responds to client emails.
            tools:
              - poll_inbox
              - send_email_response
            ---
            Body.
            """;
        var filePath = CreateSkillFile(_tempDir, "respond-to-client", md);
        var loader = new SkillLoader();

        var skill = await loader.LoadAsync("manager", filePath, CancellationToken.None);

        skill.ToolNames.Should().Contain("poll_inbox");
        skill.ToolNames.Should().Contain("send_email_response");
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);
}
