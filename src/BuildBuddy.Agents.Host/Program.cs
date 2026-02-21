using BuildBuddy.Agents.Core.Alerting;
using BuildBuddy.Agents.Core.Heartbeat;
using BuildBuddy.Agents.Core.Heartbeat.Models;
using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Core.Skills;
using BuildBuddy.Agents.Developer;
using BuildBuddy.Agents.Manager;

var builder = WebApplication.CreateBuilder(args);

// ─── Configuration ─────────────────────────────────────────────────────────
var dataPath = builder.Configuration["DataPath"] ?? "data";
Directory.CreateDirectory(dataPath);

var managerOptions = builder.Configuration
    .GetSection("Agents:Manager")
    .Get<AgentWorkerOptions>() ?? new AgentWorkerOptions { AgentId = "manager", DisplayName = "Manager Agent" };

var developerOptions = builder.Configuration
    .GetSection("Agents:Developer")
    .Get<AgentWorkerOptions>() ?? new AgentWorkerOptions { AgentId = "developer", DisplayName = "Developer Agent" };

var alertingSection = builder.Configuration.GetSection("Alerting");
var alertDestination = new AlertDestination
{
    Type = Enum.TryParse<AlertDestinationType>(alertingSection["Type"], out var alertType)
        ? alertType
        : AlertDestinationType.Webhook,
    Endpoint = alertingSection["Destination"] ?? string.Empty
};

// ─── Core Services ─────────────────────────────────────────────────────────
builder.Services.AddHttpClient<AlertService>();

builder.Services.AddSingleton<IAlertService>(sp =>
    new AlertService(
        sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(AlertService)),
        sp.GetRequiredService<ILogger<AlertService>>()));

builder.Services.AddSingleton<IHeartbeatService>(sp =>
{
    var service = new HeartbeatService(Path.Combine(dataPath, "heartbeat-status.json"));
    // Load is performed async; fire-and-forget on startup (monitor handles stale state gracefully)
    var unused = service.LoadAsync(CancellationToken.None);
    return service;
});

// ─── Manager Agent ─────────────────────────────────────────────────────────
builder.Services.AddSingleton(_ =>
{
    var registry = new SkillRegistry(new SkillLoader());
    return registry;
});

builder.Services.AddSingleton<ManagerAgentWorker>(sp =>
{
    var heartbeatService = sp.GetRequiredService<IHeartbeatService>();
    var registry = sp.GetRequiredService<SkillRegistry>();
    var watcher = new SkillWatcher(
        managerOptions.SkillsPath,
        ct => registry.ReloadAsync(ct));
    var logger = sp.GetRequiredService<ILogger<ManagerAgentWorker>>();
    return new ManagerAgentWorker(managerOptions, heartbeatService, registry, watcher, logger);
});

// ─── Developer Agent ───────────────────────────────────────────────────────
builder.Services.AddSingleton<DeveloperAgentWorker>(sp =>
{
    var heartbeatService = sp.GetRequiredService<IHeartbeatService>();
    var registry = new SkillRegistry(new SkillLoader());
    var watcher = new SkillWatcher(
        developerOptions.SkillsPath,
        ct => registry.ReloadAsync(ct));
    var logger = sp.GetRequiredService<ILogger<DeveloperAgentWorker>>();
    return new DeveloperAgentWorker(developerOptions, heartbeatService, registry, watcher, logger);
});

// ─── Heartbeat Monitor ─────────────────────────────────────────────────────
builder.Services.AddSingleton(sp => new HeartbeatMonitor(
    new[] { managerOptions, developerOptions },
    sp.GetRequiredService<IHeartbeatService>(),
    sp.GetRequiredService<IAlertService>(),
    alertDestination,
    sp.GetRequiredService<ILogger<HeartbeatMonitor>>()));

// ─── Skill Sync Service ─────────────────────────────────────────────────────
var skillSyncOpts = builder.Configuration.GetSection("SkillSync").Get<SkillSyncOptions>()
    ?? new SkillSyncOptions();
if (string.IsNullOrEmpty(skillSyncOpts.LocalSkillsPath))
    skillSyncOpts.LocalSkillsPath = Path.Combine(dataPath, "synced-skills");

builder.Services.AddHttpClient<SkillSyncService>();
builder.Services.AddSingleton<SkillSyncService>(sp =>
    new SkillSyncService(
        sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(SkillSyncService)),
        skillSyncOpts,
        sp.GetRequiredService<ILogger<SkillSyncService>>()));
builder.Services.AddSingleton<ISkillSyncService>(sp => sp.GetRequiredService<SkillSyncService>());

// ─── Hosted Services ───────────────────────────────────────────────────────
builder.Services.AddHostedService(sp => sp.GetRequiredService<ManagerAgentWorker>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<DeveloperAgentWorker>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<HeartbeatMonitor>());
builder.Services.AddHostedService(sp => sp.GetRequiredService<SkillSyncService>());

// ─── Build ─────────────────────────────────────────────────────────────────
var app = builder.Build();

// ─── Status API ────────────────────────────────────────────────────────────
app.MapGet("/agents/status", async (IHeartbeatService heartbeatService) =>
{
    var ids = new[] { "manager", "developer" };
    var agentStatuses = new List<object>();
    var now = DateTimeOffset.UtcNow;

    foreach (var id in ids)
    {
        var record = await heartbeatService.GetLatestAsync(id, CancellationToken.None);
        agentStatuses.Add(new
        {
            agentId = id,
            displayName = id == "manager" ? managerOptions.DisplayName : developerOptions.DisplayName,
            status = record?.Status.ToString() ?? AgentStatus.Inactive.ToString(),
            lastHeartbeat = record?.Timestamp,
            taskQueueDepth = record?.TaskQueueDepth ?? 0,
            sequenceNumber = record?.SequenceNumber ?? 0
        });
    }

    return Results.Ok(new { queriedAt = now, agents = agentStatuses });
});

app.MapGet("/agents/{agentId}/status", async (string agentId, IHeartbeatService heartbeatService) =>
{
    var record = await heartbeatService.GetLatestAsync(agentId, CancellationToken.None);
    if (record is null)
    {
        return Results.NotFound(new
        {
            error = "AgentNotFound",
            message = $"No agent with ID '{agentId}' is registered"
        });
    }

    return Results.Ok(new
    {
        agentId = record.AgentId,
        status = record.Status.ToString(),
        lastHeartbeat = record.Timestamp,
        taskQueueDepth = record.TaskQueueDepth,
        sequenceNumber = record.SequenceNumber
    });
});

app.MapGet("/health", () => Results.Ok(new { status = "Healthy", timestamp = DateTimeOffset.UtcNow }));

app.Run();

// Expose for integration tests
public partial class Program { }
