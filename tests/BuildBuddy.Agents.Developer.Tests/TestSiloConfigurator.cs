using BuildBuddy.Agents.Core.Alerting;
using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Core.Skills;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Orleans.TestingHost;

namespace BuildBuddy.Agents.Developer.Tests;

public sealed class TestSiloConfigurator : ISiloConfigurator
{
    public void Configure(ISiloBuilder siloBuilder)
    {
        siloBuilder
            .AddMemoryGrainStorage("Default")
            .UseInMemoryReminderService()
            .ConfigureServices(services =>
            {
                services.AddSingleton(Substitute.For<IAlertService>());
                services.AddSingleton(new AlertDestination
                {
                    Type = AlertDestinationType.Webhook,
                    Endpoint = string.Empty
                });
                services.AddSingleton<SkillLoader>();
                services.AddSingleton(Substitute.For<ISkillSyncService>());

                services.Configure<AgentWorkerOptions>("manager", o =>
                {
                    o.AgentId = "manager";
                    o.DisplayName = "Manager Agent";
                    o.HeartbeatInterval = TimeSpan.FromSeconds(60);
                    o.MissedHeartbeatThreshold = 3;
                    o.PollInterval = TimeSpan.FromSeconds(60);
                });
                services.Configure<AgentWorkerOptions>("developer", o =>
                {
                    o.AgentId = "developer";
                    o.DisplayName = "Developer Agent";
                    o.HeartbeatInterval = TimeSpan.FromSeconds(60);
                    o.MissedHeartbeatThreshold = 3;
                    o.PollInterval = TimeSpan.FromSeconds(60);
                });

                services.AddLogging(b => b.AddConsole().SetMinimumLevel(LogLevel.Warning));
            });
    }
}
