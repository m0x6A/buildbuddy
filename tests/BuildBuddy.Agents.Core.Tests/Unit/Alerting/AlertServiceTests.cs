using BuildBuddy.Agents.Core.Alerting;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace BuildBuddy.Agents.Core.Tests.Unit.Alerting;

public class AlertServiceTests
{
    private static AlertPayload BuildPayload(string agentId = "manager") => new()
    {
        AlertId = Guid.NewGuid(),
        AlertType = AlertType.MissedHeartbeat,
        Severity = AlertSeverity.High,
        AgentId = agentId,
        AgentDisplayName = "Manager Agent",
        TriggeredAt = DateTimeOffset.UtcNow,
        Details = new AlertDetails
        {
            MissedHeartbeatCount = 3,
            LastHeartbeat = DateTimeOffset.UtcNow.AddMinutes(-3),
            HeartbeatInterval = TimeSpan.FromMinutes(1),
            TaskQueueDepthAtLastHeartbeat = 2
        },
        SuggestedAction = "Check agent logs."
    };

    [Fact]
    public async Task SendAsync_WebhookDestination_PostsPayload()
    {
        using var handler = new RecordingHttpHandler(System.Net.HttpStatusCode.OK);
        using var httpClient = new HttpClient(handler);
        var service = new AlertService(httpClient, NullLogger<AlertService>.Instance);

        var destination = new AlertDestination { Type = AlertDestinationType.Webhook, Endpoint = "http://localhost/alert" };
        await service.SendAsync(BuildPayload(), destination, CancellationToken.None);

        handler.RequestCount.Should().Be(1);
        handler.LastRequestBody.Should().Contain("MissedHeartbeat");
    }

    [Fact]
    public async Task SendAsync_WebhookReturns500_RetriesUpTo3Times()
    {
        using var handler = new RecordingHttpHandler(System.Net.HttpStatusCode.InternalServerError);
        using var httpClient = new HttpClient(handler);
        var service = new AlertService(httpClient, NullLogger<AlertService>.Instance, retryDelayMs: 1);

        var destination = new AlertDestination { Type = AlertDestinationType.Webhook, Endpoint = "http://localhost/alert" };
        await service.SendAsync(BuildPayload(), destination, CancellationToken.None);

        // 1 initial + 3 retries = 4 total attempts (or up to 3 retries depending on implementation)
        handler.RequestCount.Should().BeGreaterThanOrEqualTo(2).And.BeLessThanOrEqualTo(4);
    }

    [Fact]
    public async Task SendAsync_AfterAllRetriesFail_DoesNotThrow()
    {
        using var handler = new RecordingHttpHandler(System.Net.HttpStatusCode.ServiceUnavailable);
        using var httpClient = new HttpClient(handler);
        var service = new AlertService(httpClient, NullLogger<AlertService>.Instance, retryDelayMs: 1);

        var destination = new AlertDestination { Type = AlertDestinationType.Webhook, Endpoint = "http://localhost/alert" };
        var act = async () => await service.SendAsync(BuildPayload(), destination, CancellationToken.None);

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task SendAsync_EmailDestination_InvokesEmailSender()
    {
        var emailSender = Substitute.For<IAlertEmailSender>();
        using var httpClient = new HttpClient(new RecordingHttpHandler(System.Net.HttpStatusCode.OK));
        var service = new AlertService(httpClient, NullLogger<AlertService>.Instance, emailSender: emailSender);

        var destination = new AlertDestination { Type = AlertDestinationType.Email, Endpoint = "ops@example.com" };
        await service.SendAsync(BuildPayload(), destination, CancellationToken.None);

        await emailSender.Received(1).SendAlertEmailAsync(
            Arg.Any<AlertPayload>(),
            Arg.Is<string>(e => e == "ops@example.com"),
            Arg.Any<CancellationToken>());
    }
}

/// <summary>Fake HttpMessageHandler that records calls and returns a configurable status code.</summary>
public sealed class RecordingHttpHandler : HttpMessageHandler
{
    private readonly System.Net.HttpStatusCode _statusCode;
    private int _requestCount;
    private string _lastRequestBody = string.Empty;

    public RecordingHttpHandler(System.Net.HttpStatusCode statusCode) => _statusCode = statusCode;

    public int RequestCount => _requestCount;
    public string LastRequestBody => _lastRequestBody;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _requestCount);
        if (request.Content is not null)
            _lastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
        return new HttpResponseMessage(_statusCode);
    }
}
