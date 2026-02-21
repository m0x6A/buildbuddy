using BuildBuddy.Agents.Core.Heartbeat;
using BuildBuddy.Agents.Core.Heartbeat.Models;
using FluentAssertions;

namespace BuildBuddy.Agents.Core.Tests.Unit.Heartbeat;

public class HeartbeatServiceTests : IDisposable
{
    private readonly string _tempDir;

    public HeartbeatServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"heartbeat-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task RecordAsync_WritesHeartbeatRecordToFile()
    {
        var filePath = Path.Combine(_tempDir, "heartbeat-status.json");
        var service = new HeartbeatService(filePath);
        await service.LoadAsync(CancellationToken.None);

        await service.RecordAsync("manager", AgentStatus.Active, queueDepth: 0, CancellationToken.None);

        File.Exists(filePath).Should().BeTrue();
        var content = await File.ReadAllTextAsync(filePath);
        content.Should().Contain("manager");
        content.Should().Contain("Active");
    }

    [Fact]
    public async Task RecordAsync_SequenceNumbersIncrement()
    {
        var filePath = Path.Combine(_tempDir, "heartbeat-status.json");
        var service = new HeartbeatService(filePath);
        await service.LoadAsync(CancellationToken.None);

        await service.RecordAsync("manager", AgentStatus.Active, queueDepth: 0, CancellationToken.None);
        await service.RecordAsync("manager", AgentStatus.Active, queueDepth: 1, CancellationToken.None);
        await service.RecordAsync("manager", AgentStatus.Active, queueDepth: 2, CancellationToken.None);

        var latest = await service.GetLatestAsync("manager", CancellationToken.None);
        latest.Should().NotBeNull();
        latest!.SequenceNumber.Should().Be(3);
    }

    [Fact]
    public async Task GetLatestAsync_UnknownAgent_ReturnsNull()
    {
        var filePath = Path.Combine(_tempDir, "heartbeat-status.json");
        var service = new HeartbeatService(filePath);
        await service.LoadAsync(CancellationToken.None);

        var result = await service.GetLatestAsync("nonexistent", CancellationToken.None);

        result.Should().BeNull();
    }

    [Fact]
    public async Task LoadAsync_ExistingFile_RestoresState()
    {
        var filePath = Path.Combine(_tempDir, "heartbeat-status.json");

        // Write via first instance
        var service1 = new HeartbeatService(filePath);
        await service1.LoadAsync(CancellationToken.None);
        await service1.RecordAsync("manager", AgentStatus.Active, queueDepth: 5, CancellationToken.None);

        // Load via second instance
        var service2 = new HeartbeatService(filePath);
        await service2.LoadAsync(CancellationToken.None);

        var latest = await service2.GetLatestAsync("manager", CancellationToken.None);
        latest.Should().NotBeNull();
        latest!.AgentId.Should().Be("manager");
        latest.TaskQueueDepth.Should().Be(5);
    }

    [Fact]
    public async Task RecordAsync_MultipleAgents_TracksIndependently()
    {
        var filePath = Path.Combine(_tempDir, "heartbeat-status.json");
        var service = new HeartbeatService(filePath);
        await service.LoadAsync(CancellationToken.None);

        await service.RecordAsync("manager", AgentStatus.Active, queueDepth: 0, CancellationToken.None);
        await service.RecordAsync("manager", AgentStatus.Active, queueDepth: 0, CancellationToken.None);
        await service.RecordAsync("developer", AgentStatus.Active, queueDepth: 3, CancellationToken.None);

        var managerLatest = await service.GetLatestAsync("manager", CancellationToken.None);
        var developerLatest = await service.GetLatestAsync("developer", CancellationToken.None);

        managerLatest!.SequenceNumber.Should().Be(2);
        developerLatest!.SequenceNumber.Should().Be(1);
        developerLatest.TaskQueueDepth.Should().Be(3);
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);
}
