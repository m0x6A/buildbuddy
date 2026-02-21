Feature: Developer Agent - Pull Request Review
  As a developer
  I want the Developer Agent to review PRs labelled for agent review
  So that PRs receive structured feedback quickly

  Background:
    Given the Developer Agent is running with agent label "agent-eligible"

  Scenario: Agent posts acknowledgement on PR review start
    Given a GitHub PR #10 labelled "agent-review" exists in "org/repo"
    When the Developer Agent reviews the PR
    Then an acknowledgement comment is posted on PR #10

  Scenario: Agent posts structured review with code quality assessment
    Given a GitHub PR #11 labelled "agent-review" exists in "org/repo"
    When the Developer Agent reviews the PR
    Then a structured review comment is posted covering code quality

  Scenario: Agent approves a clean PR
    Given a GitHub PR #12 labelled "agent-review" exists in "org/repo"
    And the PR has no code quality issues
    When the Developer Agent reviews the PR
    Then the review comment indicates approval or a clean assessment
