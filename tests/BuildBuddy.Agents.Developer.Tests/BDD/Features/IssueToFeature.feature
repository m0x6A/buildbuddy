Feature: Developer Agent - Issue to Feature Development
  As a development team lead
  I want the Developer Agent to autonomously pick up eligible GitHub issues and produce feature implementations
  So that simple features are delivered without manual developer assignment

  Background:
    Given the Developer Agent is running with agent label "agent-eligible"

  Scenario: Issue is claimed and marked in-progress
    Given a GitHub issue labelled "agent-eligible" and "feature-request" exists with title "Add dark mode toggle"
    When the Developer Agent completes its poll cycle
    Then the issue is claimed with the "agent-in-progress" label added
    And the issue ID is recorded in the processed message log with disposition "Claimed"

  Scenario: Draft PR is opened with description and summary
    Given the Developer Agent has claimed issue #42 "Add dark mode toggle"
    When the Developer Agent implements the feature
    Then a draft PR is opened referencing issue #42
    And the PR body includes "Closes #42"
    And the PR body includes a summary of the changes made

  Scenario: Agent comments on issue when implementation detail is insufficient
    Given a GitHub issue labelled "agent-eligible" and "feature-request" exists with title "Make it better"
    And the issue description is too vague for autonomous implementation
    When the Developer Agent attempts to implement the feature
    Then no PR is opened
    And a comment is posted on the issue explaining the missing detail
