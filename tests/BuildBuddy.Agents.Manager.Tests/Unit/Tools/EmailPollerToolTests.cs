using BuildBuddy.Agents.Core.Processing;
using BuildBuddy.Agents.Manager.Models;
using BuildBuddy.Agents.Manager.Tools;
using FluentAssertions;
using NSubstitute;

namespace BuildBuddy.Agents.Manager.Tests.Unit.Tools;

public class EmailPollerToolTests
{
    private static ProcessedMessageLog BuildLog(string agentId, params string[] processedIds)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"poller-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var log = new ProcessedMessageLog(agentId, Path.Combine(tempDir, "processed.json"));
        var loadTask = log.LoadAsync(CancellationToken.None);
        loadTask.Wait();

        foreach (var id in processedIds)
        {
            var addTask = log.AddAsync(id, BuildBuddy.Agents.Core.Models.MessageDisposition.Responded, CancellationToken.None);
            addTask.Wait();
        }
        return log;
    }

    [Fact]
    public async Task PollInboxAsync_ReturnsOnlyUnprocessedEmails()
    {
        var graphClient = Substitute.For<IEmailGraphClient>();
        graphClient.GetUnreadEmailsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<EmailSummary>>(new List<EmailSummary>
            {
                new() { MessageId = "msg-1", Subject = "Hello", Sender = "a@b.com", ReceivedAt = DateTimeOffset.UtcNow },
                new() { MessageId = "msg-2", Subject = "World", Sender = "c@d.com", ReceivedAt = DateTimeOffset.UtcNow }
            }));

        var log = BuildLog("manager", "msg-1"); // msg-1 already processed
        var tool = new EmailPollerTool(graphClient, log);

        var result = await tool.PollInboxAsync(CancellationToken.None);

        result.Should().HaveCount(1);
        result[0].MessageId.Should().Be("msg-2");
    }

    [Fact]
    public async Task PollInboxAsync_EmptyInbox_ReturnsEmptyList()
    {
        var graphClient = Substitute.For<IEmailGraphClient>();
        graphClient.GetUnreadEmailsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<EmailSummary>>(new List<EmailSummary>()));

        var log = BuildLog("manager");
        var tool = new EmailPollerTool(graphClient, log);

        var result = await tool.PollInboxAsync(CancellationToken.None);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task PollInboxAsync_GraphApiError_ReturnsEmptyList()
    {
        var graphClient = Substitute.For<IEmailGraphClient>();
        graphClient.GetUnreadEmailsAsync(Arg.Any<CancellationToken>())
            .Returns<IReadOnlyList<EmailSummary>>(_ => throw new HttpRequestException("Graph API error"));

        var log = BuildLog("manager");
        var tool = new EmailPollerTool(graphClient, log);

        var result = await tool.PollInboxAsync(CancellationToken.None);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task PollInboxAsync_SkipsAllProcessedIds()
    {
        var graphClient = Substitute.For<IEmailGraphClient>();
        graphClient.GetUnreadEmailsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<EmailSummary>>(new List<EmailSummary>
            {
                new() { MessageId = "msg-A", Subject = "A", Sender = "a@b.com", ReceivedAt = DateTimeOffset.UtcNow },
                new() { MessageId = "msg-B", Subject = "B", Sender = "b@b.com", ReceivedAt = DateTimeOffset.UtcNow }
            }));

        var log = BuildLog("manager", "msg-A", "msg-B"); // all processed
        var tool = new EmailPollerTool(graphClient, log);

        var result = await tool.PollInboxAsync(CancellationToken.None);

        result.Should().BeEmpty();
    }
}
