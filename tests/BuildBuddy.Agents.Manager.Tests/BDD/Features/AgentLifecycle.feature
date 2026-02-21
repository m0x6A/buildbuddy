Feature: Agent Heartbeat and Autonomous Lifecycle
  As an operator of the BuildBuddy autonomous agent network
  I want agents to emit heartbeats, auto-recover from failures, and expose live status
  So that I have confidence that autonomous operations are running without manual oversight

  Background:
    Given the BuildBuddy host is running
    And both the Manager Agent and Developer Agent are registered

  Scenario: Manager Agent emits initial heartbeat within 30 seconds
    When the Manager Agent worker starts
    Then within 30 seconds a heartbeat record for "manager" is written
    And the heartbeat status is "Active"

  Scenario: Agents emit heartbeats at the configured interval
    Given the Manager Agent heartbeat interval is 60 seconds
    When 130 seconds have elapsed since startup
    Then at least 2 heartbeat records have been written for "manager"
    And each heartbeat has an incrementing sequence number

  Scenario: Agent auto-recovers from a poll cycle failure within 2 minutes
    Given the Manager Agent poll cycle throws an unhandled exception
    When the retry delay of 30 seconds has elapsed
    Then the Manager Agent resumes emitting heartbeats
    And the subsequent heartbeat status is "Active"
    And the agent status API shows "manager" as "Active" within 2 minutes

  Scenario: Operator can query live agent status via the status API
    Given both agents have emitted at least one heartbeat
    When an operator sends GET /agents/status
    Then the response contains an entry for "manager" with a non-null lastHeartbeat
    And the response contains an entry for "developer" with a non-null lastHeartbeat
    And the response is returned within 10 seconds
