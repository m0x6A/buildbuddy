using BuildBuddy.Agents.Manager.Models;
using BuildBuddy.Agents.Manager.Tools;
using FluentAssertions;
using NSubstitute;

namespace BuildBuddy.Agents.Manager.Tests.Unit.Tools;

public class EmailConfidenceScorerToolTests
{
    private static EmailSummary BuildEmail(string subject, string sender = "client@example.com") =>
        new() { MessageId = Guid.NewGuid().ToString(), Subject = subject, Sender = sender, ReceivedAt = DateTimeOffset.UtcNow };

    [Fact]
    public async Task ScoreAsync_RoutineSubject_ReturnsHighConfidence()
    {
        var llmScorer = Substitute.For<IEmailConfidenceLlm>();
        llmScorer.ScoreAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ConfidenceResult { Score = 0.90, Category = "Routine" }));

        var tool = new EmailConfidenceScorerTool(llmScorer, confidenceThreshold: 0.80);
        var email = BuildEmail("Project status update request");

        var result = await tool.ScoreAsync(email, CancellationToken.None);

        result.Score.Should().BeGreaterThanOrEqualTo(0.80);
    }

    [Fact]
    public async Task ScoreAsync_LegalKeywordInSubject_ReturnsLowConfidence()
    {
        var llmScorer = Substitute.For<IEmailConfidenceLlm>();
        llmScorer.ScoreAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ConfidenceResult { Score = 0.30, Category = "Legal" }));

        var tool = new EmailConfidenceScorerTool(llmScorer, confidenceThreshold: 0.80);
        var email = BuildEmail("Contract amendment - legal review required");

        var result = await tool.ScoreAsync(email, CancellationToken.None);

        result.Score.Should().BeLessThan(0.80);
        result.MeetsThreshold.Should().BeFalse();
    }

    [Fact]
    public async Task ScoreAsync_NeverPassesEmailBodyToLlm()
    {
        string? capturedSubject = null;
        string? capturedSender = null;

        var llmScorer = Substitute.For<IEmailConfidenceLlm>();
        llmScorer.ScoreAsync(
            Arg.Do<string>(s => capturedSubject = s),
            Arg.Do<string>(s => capturedSender = s),
            Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ConfidenceResult { Score = 0.85, Category = "Routine" }));

        var tool = new EmailConfidenceScorerTool(llmScorer, confidenceThreshold: 0.80);
        var email = BuildEmail("Status update needed", sender: "vip@client.com");

        await tool.ScoreAsync(email, CancellationToken.None);

        // LLM receives subject + sender — NOT email body
        capturedSubject.Should().Be("Status update needed");
        capturedSender.Should().Be("vip@client.com");
        await llmScorer.Received(1).ScoreAsync(
            "Status update needed",
            "vip@client.com",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ScoreAsync_MeetsThreshold_WhenScoreEqualsThreshold()
    {
        var llmScorer = Substitute.For<IEmailConfidenceLlm>();
        llmScorer.ScoreAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ConfidenceResult { Score = 0.80, Category = "Routine" }));

        var tool = new EmailConfidenceScorerTool(llmScorer, confidenceThreshold: 0.80);
        var email = BuildEmail("Enquiry about services");

        var result = await tool.ScoreAsync(email, CancellationToken.None);

        result.MeetsThreshold.Should().BeTrue();
    }
}
