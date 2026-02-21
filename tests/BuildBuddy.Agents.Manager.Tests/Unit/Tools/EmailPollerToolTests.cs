using BuildBuddy.Agents.Manager.Models;
using BuildBuddy.Agents.Manager.Tools;
using FluentAssertions;
using NSubstitute;

namespace BuildBuddy.Agents.Manager.Tests.Unit.Tools;

public class EmailPollerToolTests
{
    private static Func<string, Task<bool>> BuildIsProcessed(params string[] processedIds)
    {
        var set = new HashSet<string>(processedIds);
        return id => Task.FromResult(set.Contains(id));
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

        var tool = new EmailPollerTool(graphClient, BuildIsProcessed("msg-1")); // msg-1 already processed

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

        var tool = new EmailPollerTool(graphClient, BuildIsProcessed());

        var result = await tool.PollInboxAsync(CancellationToken.None);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task PollInboxAsync_GraphApiError_ReturnsEmptyList()
    {
        var graphClient = Substitute.For<IEmailGraphClient>();
        graphClient.GetUnreadEmailsAsync(Arg.Any<CancellationToken>())
            .Returns<IReadOnlyList<EmailSummary>>(_ => throw new HttpRequestException("Graph API error"));

        var tool = new EmailPollerTool(graphClient, BuildIsProcessed());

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

        var tool = new EmailPollerTool(graphClient, BuildIsProcessed("msg-A", "msg-B")); // all processed

        var result = await tool.PollInboxAsync(CancellationToken.None);

        result.Should().BeEmpty();
    }
}
