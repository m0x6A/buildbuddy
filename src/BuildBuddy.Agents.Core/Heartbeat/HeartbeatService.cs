using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using BuildBuddy.Agents.Core.Heartbeat.Models;

namespace BuildBuddy.Agents.Core.Heartbeat;

public sealed class HeartbeatService : IHeartbeatService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _filePath;
    private readonly ConcurrentDictionary<string, HeartbeatRecord> _latestByAgent = new();
    private readonly ConcurrentDictionary<string, long> _sequenceByAgent = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public IReadOnlyList<string> RegisteredAgentIds =>
        [.. _latestByAgent.Keys];

    public HeartbeatService(string filePath)
    {
        _filePath = filePath;
    }

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath))
            return;

        var json = await File.ReadAllTextAsync(_filePath, cancellationToken);
        var file = JsonSerializer.Deserialize<HeartbeatStatusFile>(json, JsonOptions);
        if (file?.Records is null)
            return;

        foreach (var record in file.Records)
        {
            _latestByAgent[record.AgentId] = record;
            _sequenceByAgent[record.AgentId] = record.SequenceNumber;
        }
    }

    public async Task RecordAsync(
        string agentId,
        AgentStatus status,
        int queueDepth,
        CancellationToken cancellationToken)
    {
        var seq = _sequenceByAgent.AddOrUpdate(agentId, 1, (_, prev) => prev + 1);

        var record = new HeartbeatRecord
        {
            AgentId = agentId,
            Timestamp = DateTimeOffset.UtcNow,
            Status = status,
            TaskQueueDepth = queueDepth,
            SequenceNumber = seq
        };

        _latestByAgent[agentId] = record;
        await PersistAsync(cancellationToken);
    }

    public Task<HeartbeatRecord?> GetLatestAsync(string agentId, CancellationToken cancellationToken)
    {
        _latestByAgent.TryGetValue(agentId, out var record);
        return Task.FromResult(record);
    }

    private async Task PersistAsync(CancellationToken cancellationToken)
    {
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            var file = new HeartbeatStatusFile
            {
                Records = [.. _latestByAgent.Values],
                LastUpdated = DateTimeOffset.UtcNow
            };

            var json = JsonSerializer.Serialize(file, JsonOptions);
            var dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            await File.WriteAllTextAsync(_filePath, json, cancellationToken);
        }
        finally
        {
            _writeLock.Release();
        }
    }
}
