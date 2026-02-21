using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using BuildBuddy.Agents.Core.Models;

namespace BuildBuddy.Agents.Core.Processing;

public sealed class ProcessedMessageLog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _agentId;
    private readonly string _filePath;
    private readonly ConcurrentDictionary<string, ProcessedMessageEntry> _entries = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public ProcessedMessageLog(string agentId, string filePath)
    {
        _agentId = agentId;
        _filePath = filePath;
    }

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath))
            return;

        var json = await File.ReadAllTextAsync(_filePath, cancellationToken);
        var file = JsonSerializer.Deserialize<ProcessedMessageFile>(json, JsonOptions);
        if (file?.Entries is null)
            return;

        foreach (var entry in file.Entries)
            _entries[entry.MessageId] = entry;
    }

    public Task<bool> IsProcessedAsync(string messageId, CancellationToken cancellationToken)
        => Task.FromResult(_entries.ContainsKey(messageId));

    public async Task AddAsync(string messageId, MessageDisposition disposition, CancellationToken cancellationToken)
    {
        var entry = new ProcessedMessageEntry
        {
            MessageId = messageId,
            AgentId = _agentId,
            ProcessedAt = DateTimeOffset.UtcNow,
            Disposition = disposition
        };

        _entries[messageId] = entry;
        await PersistAsync(cancellationToken);
    }

    private async Task PersistAsync(CancellationToken cancellationToken)
    {
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            var file = new ProcessedMessageFile
            {
                AgentId = _agentId,
                Entries = [.. _entries.Values],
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
