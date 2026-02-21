Feature: Agent Isolation
  As an operator
  I want each agent to operate independently
  So that a failure in one agent does not cascade to the other

  Background:
    Given the BuildBuddy host is running

  Scenario: Developer Agent status is queryable independently of Manager Agent
    When I query the Developer Agent status endpoint
    Then the response contains Developer Agent information

  Scenario: Manager Agent status is queryable independently of Developer Agent
    When I query the Manager Agent status endpoint
    Then the response contains Manager Agent information

  Scenario: Global status endpoint shows both agents
    When I query the global agents status endpoint
    Then the response lists both the manager and developer agents
