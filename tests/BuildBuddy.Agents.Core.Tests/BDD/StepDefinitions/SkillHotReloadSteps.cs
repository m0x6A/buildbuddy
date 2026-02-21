using BuildBuddy.Agents.Core.Grains;
using BuildBuddy.Agents.Core.Skills;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.TestingHost;
using Reqnroll;

namespace BuildBuddy.Agents.Core.Tests.BDD.StepDefinitions;

[Binding]
public class SkillHotReloadSteps : IAsyncDisposable
{
    private readonly string _tempDir;
    private TestCluster? _cluster;
    private ISkillRegistryGrain? _skillRegistryGrain;
    private SkillSyncService? _syncService;
    private int _fetchToolResult;

    private const string ValidSkillContent = """
        ---
        name: test-skill
        description: A test skill for hot reload verification.
        ---
        # Test Skill

        Instructions for the test skill.
        """;

    public SkillHotReloadSteps()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"bdd-hotreload-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [Given("a skill registry is watching a temporary skills directory")]
    public async Task GivenRegistryWatchingDirectory()
    {
        var builder = new TestClusterBuilder();
        builder.AddSiloBuilderConfigurator<TestSiloConfigurator>();
        _cluster = builder.Build();
        await _cluster.DeployAsync();

        _skillRegistryGrain = _cluster.GrainFactory.GetGrain<ISkillRegistryGrain>("test-agent");
        await _skillRegistryGrain.LoadFromDirectoryAsync(_tempDir);
    }

    [When("a valid SKILL.md is written to the watched directory")]
    public async Task WhenSkillFileWritten()
    {
        var skillDir = Path.Combine(_tempDir, "test-skill");
        Directory.CreateDirectory(skillDir);
        await File.WriteAllTextAsync(Path.Combine(skillDir, "SKILL.md"), ValidSkillContent);

        // Simulate what SkillWatcherService does in production
        await _skillRegistryGrain!.ReloadAsync();
    }

    [Then("the registry contains the new skill within 5 seconds")]
    public async Task ThenRegistryContainsNewSkill()
    {
        var skills = await _skillRegistryGrain!.GetAllAsync();
        skills.Should().Contain(s => s.Name == "test-skill",
            "skill should appear in registry after reload");
    }

    [Given("a skill sync service is configured with a mock remote source returning a valid skill")]
    public void GivenSkillSyncServiceConfigured()
    {
        var localPath = Path.Combine(_tempDir, "synced-skills");
        Directory.CreateDirectory(localPath);

        var handler = new FakeSkillHttpHandler(ValidSkillContent);
        var httpClient = new HttpClient(handler);

        var options = new SkillSyncOptions
        {
            Enabled = true,
            SyncInterval = TimeSpan.FromHours(1),
            RemoteBaseUrl = "https://raw.githubusercontent.com/org/skills/main",
            Skills = ["test-skill"],
            LocalSkillsPath = localPath
        };

        _syncService = new SkillSyncService(httpClient, options, NullLogger<SkillSyncService>.Instance);
    }

    [When("the skill sync runs immediately")]
    public async Task WhenSkillSyncRunsImmediately()
    {
        await _syncService!.SyncNowAsync(CancellationToken.None);
    }

    [Then("the skill file is written to the local skills directory")]
    public void ThenSkillFileIsWritten()
    {
        var localPath = Path.Combine(_tempDir, "synced-skills", "test-skill", "SKILL.md");
        File.Exists(localPath).Should().BeTrue("skill file should be written to local directory after sync");
        File.ReadAllText(localPath).Should().Contain("test-skill");
    }

    [When("a manual sync is triggered via SkillFetchTool")]
    public async Task WhenManualSyncTriggeredViaSkillFetchTool()
    {
        var tool = new SkillFetchTool(_syncService!);
        _fetchToolResult = await tool.FetchAsync(CancellationToken.None);
    }

    [Then("the tool returns a count of 1 updated skill")]
    public void ThenToolReturnsCount()
    {
        _fetchToolResult.Should().Be(1);
    }

    public async ValueTask DisposeAsync()
    {
        if (_cluster is not null)
        {
            await _cluster.StopAllSilosAsync();
            _cluster.Dispose();
        }

        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    private sealed class FakeSkillHttpHandler(string content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(content)
            });
        }
    }
}
