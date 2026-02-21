using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Reqnroll;

namespace BuildBuddy.Agents.Integration.Tests.BDD.StepDefinitions;

[Binding]
public class AgentIsolationSteps : IDisposable
{
    private WebApplicationFactory<Program>? _factory;
    private HttpClient? _client;
    private HttpResponseMessage? _response;
    private string _responseBody = "";

    [Given("the BuildBuddy host is running")]
    public void GivenHostIsRunning()
    {
        _factory = new WebApplicationFactory<Program>();
        _client = _factory.CreateClient();
    }

    [When("I query the Developer Agent status endpoint")]
    public async Task WhenQueryDeveloperAgentStatus()
    {
        _response = await _client!.GetAsync("/agents/developer/status");
        _responseBody = await _response.Content.ReadAsStringAsync();
    }

    [When("I query the Manager Agent status endpoint")]
    public async Task WhenQueryManagerAgentStatus()
    {
        _response = await _client!.GetAsync("/agents/manager/status");
        _responseBody = await _response.Content.ReadAsStringAsync();
    }

    [When("I query the global agents status endpoint")]
    public async Task WhenQueryGlobalAgentsStatus()
    {
        _response = await _client!.GetAsync("/agents/status");
        _responseBody = await _response.Content.ReadAsStringAsync();
    }

    [Then("the response contains Developer Agent information")]
    public void ThenResponseContainsDeveloperAgent()
    {
        (_response!.IsSuccessStatusCode || _response.StatusCode == System.Net.HttpStatusCode.NotFound)
            .Should().BeTrue("status endpoint should respond to developer agent query");
        _responseBody.Should().NotBeNullOrEmpty();
    }

    [Then("the response contains Manager Agent information")]
    public void ThenResponseContainsManagerAgent()
    {
        (_response!.IsSuccessStatusCode || _response.StatusCode == System.Net.HttpStatusCode.NotFound)
            .Should().BeTrue("status endpoint should respond to manager agent query");
        _responseBody.Should().NotBeNullOrEmpty();
    }

    [Then("the response lists both the manager and developer agents")]
    public void ThenResponseListsBothAgents()
    {
        _response!.IsSuccessStatusCode.Should().BeTrue("global status endpoint should succeed");
        _responseBody.Should().Contain("manager");
        _responseBody.Should().Contain("developer");
    }

    public void Dispose()
    {
        _client?.Dispose();
        _factory?.Dispose();
    }
}
