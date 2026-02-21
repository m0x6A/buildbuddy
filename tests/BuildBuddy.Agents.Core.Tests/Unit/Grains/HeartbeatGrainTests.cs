using BuildBuddy.Agents.Core.Grains;
using BuildBuddy.Agents.Core.Heartbeat.Models;
using FluentAssertions;
using Orleans.TestingHost;

namespace BuildBuddy.Agents.Core.Tests.Unit.Grains;

public class HeartbeatGrainTests : IAsyncLifetime
{
    private TestCluster _cluster = null!;

    public async Task InitializeAsync()
    {
        var builder = new TestClusterBuilder();
        builder.AddSiloBuilderConfigurator<TestSiloConfigurator>();
        _cluster = builder.Build();
        await _cluster.DeployAsync();
    }

    public async Task DisposeAsync()
    {
        await _cluster.StopAllSilosAsync();
        _cluster.Dispose();
    }

    [Fact]
    public async Task GetLatestAsync_BeforeRecord_ReturnsNull()
    {
        var grain = _cluster.GrainFactory.GetGrain<IHeartbeatGrain>($"hb-test-{Guid.NewGuid():N}");

        var result = await grain.GetLatestAsync();

        result.Should().BeNull();
    }

    [Fact]
    public async Task RecordAsync_StoresHeartbeat()
    {
        var grain = _cluster.GrainFactory.GetGrain<IHeartbeatGrain>($"hb-test-{Guid.NewGuid():N}");

        await grain.RecordAsync(AgentStatus.Active, queueDepth: 2);

        var record = await grain.GetLatestAsync();
        record.Should().NotBeNull();
        record!.Status.Should().Be(AgentStatus.Active);
        record.TaskQueueDepth.Should().Be(2);
        record.SequenceNumber.Should().Be(1);
    }

    [Fact]
    public async Task RecordAsync_IncrementsSequenceNumber()
    {
        var grain = _cluster.GrainFactory.GetGrain<IHeartbeatGrain>($"hb-test-{Guid.NewGuid():N}");

        await grain.RecordAsync(AgentStatus.Active, 0);
        await grain.RecordAsync(AgentStatus.Active, 0);
        await grain.RecordAsync(AgentStatus.Active, 0);

        var record = await grain.GetLatestAsync();
        record!.SequenceNumber.Should().Be(3);
    }

    [Fact]
    public async Task ConfigureAsync_UpdatesSettings()
    {
        var grain = _cluster.GrainFactory.GetGrain<IHeartbeatGrain>($"hb-test-{Guid.NewGuid():N}");

        await grain.ConfigureAsync("Test Agent", TimeSpan.FromMinutes(2), missedHeartbeatThreshold: 5);

        // Record a heartbeat — it should still work after configure
        await grain.RecordAsync(AgentStatus.Active, 0);
        var record = await grain.GetLatestAsync();
        record.Should().NotBeNull();
    }

}
