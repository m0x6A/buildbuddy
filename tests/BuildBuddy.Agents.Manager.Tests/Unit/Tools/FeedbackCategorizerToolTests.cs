using BuildBuddy.Agents.Core.Alerting;
using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Manager.Models;
using BuildBuddy.Agents.Manager.Tools;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace BuildBuddy.Agents.Manager.Tests.Unit.Tools;

public class FeedbackCategorizerToolTests : IDisposable
{
    private readonly string _tempDir;

    public FeedbackCategorizerToolTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"feedback-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    private FeedbackCategorizerTool BuildTool(IFeedbackClassifierLlm? llm = null, IAlertService? alertService = null)
    {
        llm ??= Substitute.For<IFeedbackClassifierLlm>();
        alertService ??= Substitute.For<IAlertService>();
        return new FeedbackCategorizerTool(
            llm,
            alertService,
            new AlertDestination { Type = AlertDestinationType.Webhook, Endpoint = "http://localhost/alert" },
            Path.Combine(_tempDir, "feedback-log.json"),
            NullLogger<FeedbackCategorizerTool>.Instance);
    }

    private static EmailSummary BuildFeedbackEmail(string subject = "[Feedback] Great service!") =>
        new() { MessageId = Guid.NewGuid().ToString(), Subject = subject, Sender = "client@example.com", ReceivedAt = DateTimeOffset.UtcNow };

    [Fact]
    public async Task CategorizeAsync_ReturnsCategoryAndSentimentAndUrgency()
    {
        var llm = Substitute.For<IFeedbackClassifierLlm>();
        llm.ClassifyAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new FeedbackClassification
            {
                Category = FeedbackCategory.Complaint,
                SentimentScore = -0.7,
                UrgencyLevel = UrgencyLevel.High,
                KeyTheme = "service quality"
            }));

        var tool = BuildTool(llm: llm);
        var result = await tool.CategorizeAsync(BuildFeedbackEmail("[Feedback] Service quality concern"), CancellationToken.None);

        result.Category.Should().Be(FeedbackCategory.Complaint);
        result.SentimentScore.Should().BeInRange(-1.0, 1.0);
        result.UrgencyLevel.Should().NotBe(UrgencyLevel.Low);
        result.KeyTheme.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task CategorizeAsync_IsHighPriorityTrue_WhenUrgencyIsHigh()
    {
        var llm = Substitute.For<IFeedbackClassifierLlm>();
        llm.ClassifyAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new FeedbackClassification
            {
                Category = FeedbackCategory.Complaint,
                SentimentScore = -0.9,
                UrgencyLevel = UrgencyLevel.High,
                KeyTheme = "outage"
            }));

        var tool = BuildTool(llm: llm);
        var result = await tool.CategorizeAsync(BuildFeedbackEmail("[Feedback] URGENT"), CancellationToken.None);

        result.IsHighPriority.Should().BeTrue();
    }

    [Fact]
    public async Task CategorizeAsync_IsHighPriorityTrue_WhenUrgencyIsCritical()
    {
        var llm = Substitute.For<IFeedbackClassifierLlm>();
        llm.ClassifyAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new FeedbackClassification
            {
                Category = FeedbackCategory.BugReport,
                SentimentScore = -1.0,
                UrgencyLevel = UrgencyLevel.Critical,
                KeyTheme = "data loss"
            }));

        var tool = BuildTool(llm: llm);
        var result = await tool.CategorizeAsync(BuildFeedbackEmail("[Feedback] Critical data loss"), CancellationToken.None);

        result.IsHighPriority.Should().BeTrue();
    }

    [Fact]
    public async Task CategorizeAsync_PersistsFeedbackItemToFile()
    {
        var llm = Substitute.For<IFeedbackClassifierLlm>();
        llm.ClassifyAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new FeedbackClassification
            {
                Category = FeedbackCategory.Praise,
                SentimentScore = 0.9,
                UrgencyLevel = UrgencyLevel.Low,
                KeyTheme = "excellent support"
            }));

        var logPath = Path.Combine(_tempDir, "feedback-log.json");
        var tool = BuildTool(llm: llm);
        await tool.CategorizeAsync(BuildFeedbackEmail("[Feedback] Love the service"), CancellationToken.None);

        File.Exists(logPath).Should().BeTrue();
        var content = await File.ReadAllTextAsync(logPath);
        content.Should().Contain("Praise");
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);
}
