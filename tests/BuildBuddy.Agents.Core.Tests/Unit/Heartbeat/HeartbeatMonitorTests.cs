using BuildBuddy.Agents.Core.Alerting;
using BuildBuddy.Agents.Core.Heartbeat;
using BuildBuddy.Agents.Core.Heartbeat.Models;
using BuildBuddy.Agents.Core.Models;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace BuildBuddy.Agents.Core.Tests.Unit.Heartbeat;

public class HeartbeatMonitorTests
{
    private static IHeartbeatService BuildHeartbeatService(
        string agentId,
        DateTimeOffset? lastBeat,
        int sequenceNumber = 1)
    {
        var service = Substitute.For<IHeartbeatService>();
        service.RegisteredAgentIds.Returns([agentId]);

        var record = lastBeat is null
            ? null
            : new HeartbeatRecord
            {
                AgentId = agentId,
                Timestamp = lastBeat.Value,
                Status = AgentStatus.Active,
                TaskQueueDepth = 0,
                SequenceNumber = sequenceNumber
            };

        service.GetLatestAsync(agentId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(record));
        return service;
    }

    [Fact]
    public async Task CheckAsync_MissedBeatsReachThreshold_SendsAlert()
    {
        var alertService = Substitute.For<IAlertService>();
        var options = new AgentWorkerOptions
        {
            AgentId = "manager",
            DisplayName = "Manager Agent",
            HeartbeatInterval = TimeSpan.FromMinutes(1),
            MissedHeartbeatThreshold = 3
        };

        // Simulate last heartbeat 5 minutes ago (3+ intervals missed)
        var staleHeartbeat = DateTimeOffset.UtcNow.AddMinutes(-5);
        var heartbeatService = BuildHeartbeatService("manager", staleHeartbeat);

        var alertDestination = new AlertDestination
        {
            Type = AlertDestinationType.Webhook,
            Endpoint = "http://localhost/alert"
        };

        var monitor = new HeartbeatMonitor(
            new[] { options },
            heartbeatService,
            alertService,
            alertDestination,
            NullLogger<HeartbeatMonitor>.Instance);

        // Simulate 3 consecutive misses
        for (var i = 0; i < 3; i++)
            await monitor.CheckAllAgentsAsync(CancellationToken.None);

        await alertService.Received(1).SendAsync(
            Arg.Is<AlertPayload>(p => p.AlertType == AlertType.MissedHeartbeat && p.AgentId == "manager"),
            Arg.Any<AlertDestination>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CheckAsync_RecentHeartbeat_DoesNotSendAlert()
    {
        var alertService = Substitute.For<IAlertService>();
        var options = new AgentWorkerOptions
        {
            AgentId = "manager",
            HeartbeatInterval = TimeSpan.FromMinutes(1),
            MissedHeartbeatThreshold = 3
        };

        // Recent heartbeat — within interval
        var recentHeartbeat = DateTimeOffset.UtcNow.AddSeconds(-30);
        var heartbeatService = BuildHeartbeatService("manager", recentHeartbeat);

        var monitor = new HeartbeatMonitor(
            new[] { options },
            heartbeatService,
            alertService,
            new AlertDestination { Type = AlertDestinationType.Webhook, Endpoint = "http://localhost/alert" },
            NullLogger<HeartbeatMonitor>.Instance);

        for (var i = 0; i < 5; i++)
            await monitor.CheckAllAgentsAsync(CancellationToken.None);

        await alertService.DidNotReceive().SendAsync(
            Arg.Any<AlertPayload>(),
            Arg.Any<AlertDestination>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CheckAsync_TracksAgentsIndependently()
    {
        var alertService = Substitute.For<IAlertService>();

        var managerOptions = new AgentWorkerOptions
        {
            AgentId = "manager",
            HeartbeatInterval = TimeSpan.FromMinutes(1),
            MissedHeartbeatThreshold = 3
        };
        var developerOptions = new AgentWorkerOptions
        {
            AgentId = "developer",
            HeartbeatInterval = TimeSpan.FromMinutes(1),
            MissedHeartbeatThreshold = 3
        };

        var heartbeatService = Substitute.For<IHeartbeatService>();
        heartbeatService.RegisteredAgentIds.Returns(["manager", "developer"]);

        // Manager: stale; Developer: recent
        heartbeatService.GetLatestAsync("manager", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<HeartbeatRecord?>(new HeartbeatRecord
            {
                AgentId = "manager",
                Timestamp = DateTimeOffset.UtcNow.AddMinutes(-5),
                Status = AgentStatus.Active,
                TaskQueueDepth = 0,
                SequenceNumber = 1
            }));
        heartbeatService.GetLatestAsync("developer", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<HeartbeatRecord?>(new HeartbeatRecord
            {
                AgentId = "developer",
                Timestamp = DateTimeOffset.UtcNow.AddSeconds(-30),
                Status = AgentStatus.Active,
                TaskQueueDepth = 0,
                SequenceNumber = 1
            }));

        var monitor = new HeartbeatMonitor(
            new[] { managerOptions, developerOptions },
            heartbeatService,
            alertService,
            new AlertDestination { Type = AlertDestinationType.Webhook, Endpoint = "http://localhost/alert" },
            NullLogger<HeartbeatMonitor>.Instance);

        for (var i = 0; i < 3; i++)
            await monitor.CheckAllAgentsAsync(CancellationToken.None);

        // Only manager should have triggered an alert
        await alertService.Received(1).SendAsync(
            Arg.Is<AlertPayload>(p => p.AgentId == "manager"),
            Arg.Any<AlertDestination>(),
            Arg.Any<CancellationToken>());
        await alertService.DidNotReceive().SendAsync(
            Arg.Is<AlertPayload>(p => p.AgentId == "developer"),
            Arg.Any<AlertDestination>(),
            Arg.Any<CancellationToken>());
    }
}
