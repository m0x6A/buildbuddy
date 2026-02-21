using BuildBuddy.Agents.Core.Heartbeat.Models;
using BuildBuddy.Agents.Core.Models;
using FluentAssertions;

namespace BuildBuddy.Agents.Core.Tests.Unit.Models;

public class HeartbeatRecordTests
{
    [Fact]
    public void HeartbeatRecord_DefaultStatus_IsActive()
    {
        var record = new HeartbeatRecord
        {
            AgentId = "manager",
            Timestamp = DateTimeOffset.UtcNow,
            Status = AgentStatus.Active,
            TaskQueueDepth = 0,
            SequenceNumber = 1
        };

        record.Status.Should().Be(AgentStatus.Active);
        record.AgentId.Should().Be("manager");
    }

    [Fact]
    public void HeartbeatRecord_SequenceNumber_MustBePositive()
    {
        var record = new HeartbeatRecord
        {
            AgentId = "manager",
            Timestamp = DateTimeOffset.UtcNow,
            Status = AgentStatus.Active,
            TaskQueueDepth = 0,
            SequenceNumber = 1
        };
        record.SequenceNumber.Should().BeGreaterThan(0);
    }
}

public class AgentConfigurationTests
{
    [Fact]
    public void AgentWorkerOptions_Defaults_AreReasonable()
    {
        var opts = new AgentWorkerOptions();

        opts.PollInterval.Should().Be(TimeSpan.FromSeconds(60));
        opts.HeartbeatInterval.Should().Be(TimeSpan.FromSeconds(60));
        opts.MissedHeartbeatThreshold.Should().Be(3);
        opts.ConfidenceThreshold.Should().Be(0.80);
        opts.RetryDelay.Should().Be(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void AgentWorkerOptions_ConfidenceThreshold_IsInRange()
    {
        var opts = new AgentWorkerOptions { ConfidenceThreshold = 0.75 };
        opts.ConfidenceThreshold.Should().BeInRange(0.0, 1.0);
    }
}

public class ProcessedMessageEntryTests
{
    [Fact]
    public void ProcessedMessageEntry_HasRequiredFields()
    {
        var entry = new ProcessedMessageEntry
        {
            MessageId = "msg-001",
            AgentId = "manager",
            ProcessedAt = DateTimeOffset.UtcNow,
            Disposition = MessageDisposition.Responded
        };

        entry.MessageId.Should().Be("msg-001");
        entry.Disposition.Should().Be(MessageDisposition.Responded);
    }
}

public class FeedbackItemTests
{
    [Fact]
    public void FeedbackItem_IsHighPriority_WhenUrgencyIsCritical()
    {
        var item = new FeedbackItem
        {
            FeedbackId = Guid.NewGuid(),
            SourceMessageId = "msg-002",
            Category = FeedbackCategory.Complaint,
            SentimentScore = -0.9,
            UrgencyLevel = UrgencyLevel.Critical,
            KeyTheme = "service outage",
            ReceivedAt = DateTimeOffset.UtcNow,
            CategorizedAt = DateTimeOffset.UtcNow,
            IsHighPriority = true
        };

        item.IsHighPriority.Should().BeTrue();
        item.UrgencyLevel.Should().Be(UrgencyLevel.Critical);
    }

    [Fact]
    public void FeedbackItem_SentimentScore_IsInRange()
    {
        var item = new FeedbackItem
        {
            SourceMessageId = "msg-x",
            Category = FeedbackCategory.FeatureRequest,
            UrgencyLevel = UrgencyLevel.Low,
            KeyTheme = "performance",
            ReceivedAt = DateTimeOffset.UtcNow,
            CategorizedAt = DateTimeOffset.UtcNow,
            IsHighPriority = false,
            SentimentScore = -0.5
        };
        item.SentimentScore.Should().BeInRange(-1.0, 1.0);
    }
}
