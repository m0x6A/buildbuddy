using BuildBuddy.Agents.Core.Alerting;
using BuildBuddy.Agents.Core.Models;
using BuildBuddy.Agents.Core.Processing;
using BuildBuddy.Agents.Manager.Models;
using BuildBuddy.Agents.Manager.Tools;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Reqnroll;

namespace BuildBuddy.Agents.Manager.Tests.BDD.StepDefinitions;

[Binding]
public class FeedbackCollectionSteps : IDisposable
{
    private readonly ScenarioContext _ctx;
    private readonly string _tempDir;
    private readonly string _feedbackLogPath;
    private readonly List<AlertPayload> _sentAlerts = [];
    private FeedbackCategorizerTool? _categorizerTool;
    private FeedbackSummarizerTool? _summarizerTool;
    private FeedbackItem? _lastFeedbackResult;
    private string? _summaryResult;

    public FeedbackCollectionSteps(ScenarioContext ctx)
    {
        _ctx = ctx;
        _tempDir = Path.Combine(Path.GetTempPath(), $"bdd-feedback-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _feedbackLogPath = Path.Combine(_tempDir, "feedback-log.json");
    }

    private FeedbackCategorizerTool BuildCategorizer(UrgencyLevel urgency = UrgencyLevel.Low)
    {
        var llm = Substitute.For<IFeedbackClassifierLlm>();
        llm.ClassifyAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new FeedbackClassification
            {
                Category = FeedbackCategory.Complaint,
                SentimentScore = -0.6,
                UrgencyLevel = urgency,
                KeyTheme = "service quality"
            }));

        var alertService = Substitute.For<IAlertService>();
        alertService
            .When(x => x.SendAsync(Arg.Any<AlertPayload>(), Arg.Any<AlertDestination>(), Arg.Any<CancellationToken>()))
            .Do(call => _sentAlerts.Add(call.Arg<AlertPayload>()));

        return new FeedbackCategorizerTool(
            llm, alertService,
            new AlertDestination { Type = AlertDestinationType.Webhook, Endpoint = "http://localhost/alert" },
            _feedbackLogPath,
            NullLogger<FeedbackCategorizerTool>.Instance);
    }

    [Given(@"a feedback email arrives with subject ""(.+)"" from ""(.+)""")]
    public void GivenFeedbackEmailArrives(string subject, string sender)
    {
        _ctx["feedbackEmail"] = new EmailSummary
        {
            MessageId = $"feedback-{Guid.NewGuid():N}",
            Subject = subject,
            Sender = sender,
            ReceivedAt = DateTimeOffset.UtcNow
        };

        var urgency = subject.Contains("URGENT") || subject.Contains("down")
            ? UrgencyLevel.Critical
            : UrgencyLevel.Low;

        _categorizerTool = BuildCategorizer(urgency);
    }

    [When("the feedback categorizer processes the email")]
    public async Task WhenFeedbackCategorizerProcessesEmail()
    {
        var email = (EmailSummary)_ctx["feedbackEmail"];
        _lastFeedbackResult = await _categorizerTool!.CategorizeAsync(email, CancellationToken.None);
    }

    [Then("the email is categorized with a category, sentiment, and urgency")]
    public void ThenEmailIsCategorized()
    {
        _lastFeedbackResult.Should().NotBeNull();
        _lastFeedbackResult!.Category.Should().BeOneOf(
            FeedbackCategory.Complaint, FeedbackCategory.BugReport,
            FeedbackCategory.FeatureRequest, FeedbackCategory.Praise,
            FeedbackCategory.Question, FeedbackCategory.Other);
        _lastFeedbackResult.SentimentScore.Should().BeInRange(-1.0, 1.0);
    }

    [Then("the feedback item is persisted to the feedback log")]
    public void ThenFeedbackItemPersisted()
    {
        File.Exists(_feedbackLogPath).Should().BeTrue();
        var content = File.ReadAllText(_feedbackLogPath);
        content.Should().Contain(_lastFeedbackResult!.SourceMessageId);
    }

    [Given("the following feedback items have been logged:")]
    public async Task GivenFeedbackItemsLogged(Table table)
    {
        _categorizerTool = BuildCategorizer();
        var now = DateTimeOffset.UtcNow;

        foreach (var row in table.Rows)
        {
            var category = Enum.Parse<FeedbackCategory>(row["Category"]);
            var count = int.Parse(row["Count"]);

            for (var i = 0; i < count; i++)
            {
                var email = new EmailSummary
                {
                    MessageId = $"msg-{category}-{i}",
                    Subject = $"[Feedback] {category} item {i}",
                    Sender = "client@example.com",
                    ReceivedAt = now.AddDays(-i)
                };

                // Customize the LLM response for each category
                var llm = Substitute.For<IFeedbackClassifierLlm>();
                llm.ClassifyAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                    .Returns(Task.FromResult(new FeedbackClassification
                    {
                        Category = category,
                        SentimentScore = 0.0,
                        UrgencyLevel = UrgencyLevel.Low,
                        KeyTheme = category.ToString().ToLower()
                    }));

                var alertService = Substitute.For<IAlertService>();
                var tool = new FeedbackCategorizerTool(
                    llm, alertService,
                    new AlertDestination { Type = AlertDestinationType.Webhook, Endpoint = "" },
                    _feedbackLogPath,
                    NullLogger<FeedbackCategorizerTool>.Instance);

                await tool.CategorizeAsync(email, CancellationToken.None);
            }
        }

        _summarizerTool = new FeedbackSummarizerTool(_feedbackLogPath);
    }

    [When(@"a feedback summary is requested for the last (\d+) days")]
    public async Task WhenFeedbackSummaryRequested(int days)
    {
        _summarizerTool ??= new FeedbackSummarizerTool(_feedbackLogPath);
        _summaryResult = await _summarizerTool.SummarizeAsync(
            DateTimeOffset.UtcNow.AddDays(-days),
            DateTimeOffset.UtcNow,
            CancellationToken.None);
    }

    [Then("the summary contains counts by category")]
    public void ThenSummaryContainsCountsByCategory()
    {
        _summaryResult.Should().NotBeNullOrEmpty();
        _summaryResult.Should().Contain("Complaint");
        _summaryResult.Should().Contain("Praise");
        _summaryResult.Should().Contain("BugReport");
    }

    [Then("the summary is formatted as markdown")]
    public void ThenSummaryIsMarkdown()
    {
        _summaryResult.Should().Contain("##");
        _summaryResult.Should().Contain("**");
    }

    [Then("the feedback is categorized as high priority")]
    public void ThenFeedbackIsHighPriority()
    {
        _lastFeedbackResult.Should().NotBeNull();
        _lastFeedbackResult!.IsHighPriority.Should().BeTrue();
    }

    [Then("an operator alert is raised for the urgent feedback")]
    public void ThenOperatorAlertRaisedForUrgentFeedback()
    {
        _sentAlerts.Should().HaveCountGreaterThanOrEqualTo(1);
        _sentAlerts.Should().Contain(a => a.AlertType == AlertType.HumanReviewRequired);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
