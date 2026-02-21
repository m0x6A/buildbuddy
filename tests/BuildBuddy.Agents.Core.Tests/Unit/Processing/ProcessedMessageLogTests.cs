using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Core.Processing;
using FluentAssertions;

namespace BuildBuddy.Agents.Core.Tests.Unit.Processing;

public class ProcessedMessageLogTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _logFile;

    public ProcessedMessageLogTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"proclog-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _logFile = Path.Combine(_tempDir, "processed-messages.json");
    }

    [Fact]
    public async Task IsProcessedAsync_UnknownId_ReturnsFalse()
    {
        var log = new ProcessedMessageLog("agent-1", _logFile);
        await log.LoadAsync(CancellationToken.None);

        var result = await log.IsProcessedAsync("msg-unknown", CancellationToken.None);

        result.Should().BeFalse();
    }

    [Fact]
    public async Task AddAsync_PersistsEntryToDisk()
    {
        var log = new ProcessedMessageLog("agent-1", _logFile);
        await log.LoadAsync(CancellationToken.None);

        await log.AddAsync("msg-001", MessageDisposition.Responded, CancellationToken.None);

        File.Exists(_logFile).Should().BeTrue();
        var content = await File.ReadAllTextAsync(_logFile);
        content.Should().Contain("msg-001");
    }

    [Fact]
    public async Task IsProcessedAsync_AfterAdd_ReturnsTrue()
    {
        var log = new ProcessedMessageLog("agent-1", _logFile);
        await log.LoadAsync(CancellationToken.None);

        await log.AddAsync("msg-002", MessageDisposition.Flagged, CancellationToken.None);

        var result = await log.IsProcessedAsync("msg-002", CancellationToken.None);
        result.Should().BeTrue();
    }

    [Fact]
    public async Task LoadAsync_ExistingFile_RestoresEntries()
    {
        // Pre-populate log file via first instance
        var log1 = new ProcessedMessageLog("agent-1", _logFile);
        await log1.LoadAsync(CancellationToken.None);
        await log1.AddAsync("msg-003", MessageDisposition.Claimed, CancellationToken.None);

        // Second instance reads same file
        var log2 = new ProcessedMessageLog("agent-1", _logFile);
        await log2.LoadAsync(CancellationToken.None);

        var result = await log2.IsProcessedAsync("msg-003", CancellationToken.None);
        result.Should().BeTrue();
    }

    [Fact]
    public async Task AddAsync_MultipleEntries_AllPersisted()
    {
        var log = new ProcessedMessageLog("agent-1", _logFile);
        await log.LoadAsync(CancellationToken.None);

        await log.AddAsync("msg-A", MessageDisposition.Responded, CancellationToken.None);
        await log.AddAsync("msg-B", MessageDisposition.Flagged, CancellationToken.None);
        await log.AddAsync("msg-C", MessageDisposition.Skipped, CancellationToken.None);

        (await log.IsProcessedAsync("msg-A", CancellationToken.None)).Should().BeTrue();
        (await log.IsProcessedAsync("msg-B", CancellationToken.None)).Should().BeTrue();
        (await log.IsProcessedAsync("msg-C", CancellationToken.None)).Should().BeTrue();
        (await log.IsProcessedAsync("msg-D", CancellationToken.None)).Should().BeFalse();
    }

    [Fact]
    public async Task LoadAsync_MissingFile_StartsEmpty()
    {
        var missingPath = Path.Combine(_tempDir, "does-not-exist.json");
        var log = new ProcessedMessageLog("agent-1", missingPath);

        await log.LoadAsync(CancellationToken.None);

        var result = await log.IsProcessedAsync("any-id", CancellationToken.None);
        result.Should().BeFalse();
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);
}
